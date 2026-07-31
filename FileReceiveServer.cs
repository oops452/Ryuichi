using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace KantanIpFileShare;

internal sealed class FileReceiveServer : IDisposable
{
    public const int Port = 50505;

    private readonly Action<string> _log;
    private readonly Action<int> _progress;
    private readonly Func<string> _getReceiveDir;
    private readonly Func<string> _getAllowedPeerIp;

    private TcpListener? _listener;
    private CancellationTokenSource? _cts;

    public FileReceiveServer(
        Action<string> log,
        Action<int> progress,
        Func<string> getReceiveDir,
        Func<string> getAllowedPeerIp
    )
    {
        _log = log;
        _progress = progress;
        _getReceiveDir = getReceiveDir;
        _getAllowedPeerIp = getAllowedPeerIp;
    }

    public void Start()
    {
        if (_listener is not null)
        {
            return;
        }

        _cts = new CancellationTokenSource();
        _listener = new TcpListener(IPAddress.Any, Port);
        _listener.Start();

        _log("受信待ちを開始しました。");

        _ = Task.Run(() => AcceptLoopAsync(_cts.Token));
    }

    private async Task AcceptLoopAsync(CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            try
            {
                if (_listener is null)
                {
                    return;
                }

                using TcpClient client = await _listener.AcceptTcpClientAsync(token);

                IPEndPoint? remoteEndPoint = client.Client.RemoteEndPoint as IPEndPoint;
                string remote = remoteEndPoint?.ToString() ?? "不明";
                string remoteIp = remoteEndPoint is null
                    ? ""
                    : NormalizeIp(remoteEndPoint.Address);

                if (!IsAllowedRemoteIp(remoteIp))
                {
                    _log($"許可していないIPからの接続を拒否しました: {remote}");
                    continue;
                }

                _log($"接続を受けました: {remote}");

                await ReceiveOneFileAsync(client, token);
            }
            catch (OperationCanceledException)
            {
                return;
            }
            catch (ObjectDisposedException)
            {
                return;
            }
            catch (Exception ex)
            {
                _log($"受信エラー: {ex.Message}");
            }
        }
    }

    private bool IsAllowedRemoteIp(string remoteIp)
    {
        string allowed = (_getAllowedPeerIp() ?? "").Trim();

        if (string.IsNullOrWhiteSpace(allowed))
        {
            return true;
        }

        if (string.IsNullOrWhiteSpace(remoteIp))
        {
            return false;
        }

        if (!IPAddress.TryParse(allowed, out IPAddress? allowedAddress))
        {
            return false;
        }

        string normalizedAllowed = NormalizeIp(allowedAddress);

        return string.Equals(remoteIp, normalizedAllowed, StringComparison.OrdinalIgnoreCase);
    }

    private static string NormalizeIp(IPAddress address)
    {
        if (address.IsIPv4MappedToIPv6)
        {
            return address.MapToIPv4().ToString();
        }

        return address.ToString();
    }

    private async Task ReceiveOneFileAsync(TcpClient client, CancellationToken token)
    {
        NetworkStream stream = client.GetStream();

        byte[] intBuffer = new byte[4];
        byte[] longBuffer = new byte[8];

        bool hasHeader = await TryReadExactAsync(stream, intBuffer, token);

        if (!hasHeader)
        {
            _log("接続確認を受けました。");
            _progress(0);
            return;
        }

        int nameLength = BitConverter.ToInt32(intBuffer, 0);

        if (nameLength == 0)
        {
            _log("接続確認を受けました。");
            _progress(0);
            return;
        }

        if (nameLength < 0 || nameLength > 4096)
        {
            throw new InvalidDataException("ファイル名情報が不正です。");
        }

        byte[] nameBuffer = new byte[nameLength];
        await ReadExactAsync(stream, nameBuffer, token);

        string fileName = Encoding.UTF8.GetString(nameBuffer);
        fileName = Path.GetFileName(fileName);

        await ReadExactAsync(stream, longBuffer, token);
        long fileSize = BitConverter.ToInt64(longBuffer, 0);

        if (fileSize < 0)
        {
            throw new InvalidDataException("ファイルサイズ情報が不正です。");
        }

        string receiveDir = _getReceiveDir();

        if (string.IsNullOrWhiteSpace(receiveDir))
        {
            receiveDir = AppPaths.DefaultReceiveDir;
        }

        Directory.CreateDirectory(receiveDir);

        string finalPath = CreateNonDuplicatePath(Path.Combine(receiveDir, fileName));
        string partPath = finalPath + ".part";

        if (File.Exists(partPath))
        {
            File.Delete(partPath);
        }

        _log($"受信開始: {fileName} / {fileSize:N0} bytes");

        byte[] buffer = new byte[1024 * 1024];
        long received = 0;

        try
        {
            await using (FileStream fileStream = new(
                partPath,
                FileMode.Create,
                FileAccess.Write,
                FileShare.None,
                bufferSize: 1024 * 1024,
                useAsync: true
            ))
            {
                while (received < fileSize)
                {
                    int readSize = (int)Math.Min(buffer.Length, fileSize - received);
                    int read = await stream.ReadAsync(buffer.AsMemory(0, readSize), token);

                    if (read <= 0)
                    {
                        throw new IOException("受信中に接続が切れました。");
                    }

                    await fileStream.WriteAsync(buffer.AsMemory(0, read), token);
                    received += read;

                    int percent = fileSize == 0 ? 100 : (int)(received * 100 / fileSize);
                    _progress(percent);
                }
            }

            File.Move(partPath, finalPath);

            _progress(100);
            _log($"受信完了: {Path.GetFileName(finalPath)}");
            _log($"保存先: {Path.GetDirectoryName(finalPath)}");
        }
        catch
        {
            try
            {
                if (File.Exists(partPath))
                {
                    File.Delete(partPath);
                    _log("受信中断: 一時ファイルを削除しました。");
                }
            }
            catch
            {
            }

            throw;
        }
    }

    private static async Task<bool> TryReadExactAsync(NetworkStream stream, byte[] buffer, CancellationToken token)
    {
        int offset = 0;

        while (offset < buffer.Length)
        {
            int read = await stream.ReadAsync(buffer.AsMemory(offset, buffer.Length - offset), token);

            if (read <= 0)
            {
                return false;
            }

            offset += read;
        }

        return true;
    }

    private static async Task ReadExactAsync(NetworkStream stream, byte[] buffer, CancellationToken token)
    {
        bool ok = await TryReadExactAsync(stream, buffer, token);

        if (!ok)
        {
            throw new IOException("必要なデータを受信できませんでした。");
        }
    }

    private static string CreateNonDuplicatePath(string path)
    {
        if (!File.Exists(path))
        {
            return path;
        }

        string dir = Path.GetDirectoryName(path) ?? "";
        string name = Path.GetFileNameWithoutExtension(path);
        string ext = Path.GetExtension(path);

        for (int i = 1; i < 10000; i++)
        {
            string candidate = Path.Combine(dir, $"{name}_{i}{ext}");

            if (!File.Exists(candidate))
            {
                return candidate;
            }
        }

        throw new IOException("保存ファイル名を作成できませんでした。");
    }

    public void Stop()
    {
        try
        {
            _cts?.Cancel();
            _listener?.Stop();
        }
        catch
        {
        }
        finally
        {
            _listener = null;
            _cts?.Dispose();
            _cts = null;
            _progress(0);
        }
    }

    public void Dispose()
    {
        Stop();
    }
}