using System.Collections.Concurrent;
using System.IO.Pipes;
using System.Text;

namespace FileConverter;

/// <summary>
/// 탐색기는 여러 파일을 선택해 메뉴를 누르면 파일마다 프로그램을 하나씩 따로 실행한다.
/// 가장 먼저 뜬 프로세스가 "대표"가 되어 나머지가 보낸 경로를 잠깐 모은 뒤 한 번에 처리한다.
/// </summary>
public static class SingleInstance
{
    private static readonly TimeSpan QuietPeriod = TimeSpan.FromMilliseconds(700);
    private const byte Ack = 1;

    /// <returns>대표 프로세스면 모은 전체 경로, 다른 프로세스에 넘겼으면 null</returns>
    public static List<string>? Collect(string verbId, string path)
    {
        var key = $"FileConverter.{verbId}.{Environment.UserName}";
        for (var attempt = 0; attempt < 30; attempt++)
        {
            var mutex = new Mutex(true, @"Local\" + key, out var isPrimary);
            if (isPrimary)
            {
                try { return Serve(key, path); }
                finally { mutex.ReleaseMutex(); mutex.Dispose(); }
            }
            mutex.Dispose();
            if (TrySend(key, path)) return null;
            Thread.Sleep(100); // 대표가 막 끝나는 중이면 잠시 후 다시 시도
        }
        return [path];
    }

    private static List<string> Serve(string pipeName, string firstPath)
    {
        var paths = new ConcurrentQueue<string>([firstPath]);
        long lastReceived = DateTime.UtcNow.Ticks;
        using var cts = new CancellationTokenSource();

        var listener = Task.Run(async () =>
        {
            while (!cts.IsCancellationRequested)
            {
                using var server = new NamedPipeServerStream(pipeName, PipeDirection.InOut, 1,
                    PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
                try { await server.WaitForConnectionAsync(cts.Token); }
                catch (OperationCanceledException) { return; }

                // 연결된 클라이언트는 취소와 관계없이 끝까지 받아서 응답한다 (경로 유실 방지).
                try
                {
                    var path = await new StreamReader(server, Encoding.UTF8, leaveOpen: true).ReadLineAsync();
                    if (!string.IsNullOrWhiteSpace(path))
                    {
                        paths.Enqueue(path);
                        Interlocked.Exchange(ref lastReceived, DateTime.UtcNow.Ticks);
                    }
                    server.WriteByte(Ack);
                    server.Flush();
                }
                catch (IOException) { /* 클라이언트가 먼저 끊김 → 클라이언트가 재시도 */ }
            }
        });

        while (DateTime.UtcNow.Ticks - Interlocked.Read(ref lastReceived) < QuietPeriod.Ticks)
            Thread.Sleep(100);
        cts.Cancel();
        listener.Wait();
        return paths.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }

    private static bool TrySend(string pipeName, string path)
    {
        try
        {
            using var client = new NamedPipeClientStream(".", pipeName, PipeDirection.InOut);
            client.Connect(1000);
            var bytes = Encoding.UTF8.GetBytes(path + "\n");
            client.Write(bytes);
            client.Flush();
            var reply = client.ReadAsync(new byte[1]).AsTask();
            return reply.Wait(2000) && reply.Result == 1; // 응답 1바이트를 받았으면 전달 성공
        }
        catch (Exception e) when (e is IOException or TimeoutException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
