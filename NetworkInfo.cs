using System.Net;
using System.Net.Sockets;

namespace KantanIpFileShare;

internal static class NetworkInfo
{
    public static string GetLocalIPv4()
    {
        try
        {
            foreach (IPAddress address in Dns.GetHostAddresses(Dns.GetHostName()))
            {
                if (address.AddressFamily == AddressFamily.InterNetwork)
                {
                    string ip = address.ToString();
                    if (!ip.StartsWith("127."))
                    {
                        return ip;
                    }
                }
            }
        }
        catch
        {
        }

        return "取得できませんでした";
    }
}
