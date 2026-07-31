using System;
using System.Net;
using System.Runtime.InteropServices;

namespace KantanIpFileShare;

internal sealed class UpnpPortMapper : IDisposable
{
    private readonly int _port;
    private readonly string _description;
    private bool _openedByThisApp;

    public UpnpPortMapper(int port, string description)
    {
        _port = port;
        _description = description;
    }

    public bool Open(Action<string> log)
    {
        try
        {
            string localIp = NetworkInfo.GetLocalIPv4();

            if (string.IsNullOrWhiteSpace(localIp) || localIp == "取得できませんでした")
            {
                log("ルーターのポート開放に失敗しました。自分のIPを取得できません。");
                return false;
            }

            Type? upnpType = Type.GetTypeFromProgID("HNetCfg.NATUPnP");

            if (upnpType is null)
            {
                log("ルーターのUPnP機能を利用できません。");
                return false;
            }

            dynamic nat = Activator.CreateInstance(upnpType)!;
            dynamic mappings = nat.StaticPortMappingCollection;

            if (mappings is null)
            {
                log("ルーターのUPnPが無効、または未対応です。");
                return false;
            }

            try
            {
                dynamic? existing = mappings.Item(_port, "TCP");

                if (existing is not null)
                {
                    string existingDescription = "";

                    try
                    {
                        existingDescription = existing.Description;
                    }
                    catch
                    {
                    }

                    if (!existingDescription.Contains(_description, StringComparison.OrdinalIgnoreCase))
                    {
                        log($"TCP {_port} は別の設定で使用中です。UPnP開放を中止しました。");
                        return false;
                    }

                    try
                    {
                        mappings.Remove(_port, "TCP");
                    }
                    catch
                    {
                    }
                }
            }
            catch
            {
            }

            mappings.Add(
                _port,
                "TCP",
                _port,
                localIp,
                true,
                _description
            );

            _openedByThisApp = true;
            log($"ルーターのポート開放に成功しました: {_port}");
            return true;
        }
        catch (COMException ex)
        {
            log($"ルーターのポート開放に失敗しました: {ex.Message}");
            return false;
        }
        catch (Exception ex)
        {
            log($"ルーターのポート開放に失敗しました: {ex.Message}");
            return false;
        }
    }

    public void Close(Action<string> log)
    {
        if (!_openedByThisApp)
        {
            return;
        }

        try
        {
            Type? upnpType = Type.GetTypeFromProgID("HNetCfg.NATUPnP");

            if (upnpType is null)
            {
                log("ルーターのポート開放解除に失敗しました。UPnP機能を利用できません。");
                return;
            }

            dynamic nat = Activator.CreateInstance(upnpType)!;
            dynamic mappings = nat.StaticPortMappingCollection;

            if (mappings is null)
            {
                log("ルーターのポート開放解除に失敗しました。UPnPが無効、または未対応です。");
                return;
            }

            mappings.Remove(_port, "TCP");
            _openedByThisApp = false;

            log($"ルーターのポート開放を解除しました: {_port}");
        }
        catch (Exception ex)
        {
            log($"ルーターのポート開放解除に失敗しました: {ex.Message}");
        }
    }

    public void Dispose()
    {
    }
}