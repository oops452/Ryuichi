using System;
using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace KantanIpFileShare;

internal static class FileTransferClient
{
    public static async Task SendOneFileAsync(
        string peerIp,
        string filePath,
        Action<string> log,
        Action<int> progress,
        CancellationToken token = default)
    {
        if (!File.Exists(filePath))
        {
            throw new FileNotFoundException("送信ファイルが見つかりません。", filePath);
        }

        FileInfo fileInfo = new(filePath);
        string fileName = fileInfo.Name;
        long fileSize = fileInfo.Length;

        log($"送信接続開始: {peerIp}:{FileReceiveServer.Port}");
        log($"送信開始: {fileName} / {fileSize:N0} bytes");

        using TcpClient client = new();
        await client.ConnectAsync(peerIp, FileReceiveServer.Port, token);

        NetworkStream stream = client.GetStream();

        byte[] nameBytes = Encoding.UTF8.GetBytes(fileName);
        byte[] nameLengthBytes = BitConverter.GetBytes(nameBytes.Length);
        byte[] fileSizeBytes = BitConverter.GetBytes(fileSize);

        await stream.WriteAsync(nameLengthBytes.AsMemory(0, nameLengthBytes.Length), token);
        await stream.WriteAsync(nameBytes.AsMemory(0, nameBytes.Length), token);
        await stream.WriteAsync(fileSizeBytes.AsMemory(0, fileSizeBytes.Length), token);

        byte[] buffer = new byte[1024 * 1024];
        long sent = 0;

        await using FileStream fileStream = new(
            filePath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            bufferSize: 1024 * 1024,
            useAsync: true
        );

        while (true)
        {
            int read = await fileStream.ReadAsync(buffer.AsMemory(0, buffer.Length), token);

            if (read <= 0)
            {
                break;
            }

            await stream.WriteAsync(buffer.AsMemory(0, read), token);

            sent += read;
            int percent = fileSize == 0 ? 100 : (int)(sent * 100 / fileSize);
            progress(percent);
        }

        await stream.FlushAsync(token);

        progress(100);
        log($"送信完了: {fileName}");
    }
}
