using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Text;

/// <summary>
/// 작성자 : 김형진
/// 접속 정보를 짧은 초대 코드로 바꾸고 되돌린다.
///
/// 지금은 IPv4 주소와 포트를 그대로 인코딩한다 - 진짜 은닉이 아니라 "눈에 안 띄게" 하는 수준이다.
/// 나중에 Steam 로비나 릴레이로 갈아탈 때 이 클래스의 Encode/TryDecode 구현만 바꾸면 되도록,
/// 바깥(UI)에서는 코드 문자열만 알고 IP는 모르게 막아둔다.
/// </summary>
public static class InviteCode
{
    // Base32라서 정확히 32자여야 한다 - 인코딩은 5비트(0~31)만 쓰는데 목록이 더 길면
    // 디코딩의 IndexOf가 31을 넘는 값을 돌려줘 비트가 조용히 깨진다.
    // 받아 적을 때 헷갈리는 짝(0/O, 1/I)은 빼두었다.
    private const string Alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

    public static string Encode(string ipAddress, ushort port)
    {
        if (!IPAddress.TryParse(ipAddress, out IPAddress parsed)) return string.Empty;

        byte[] ip = parsed.GetAddressBytes();
        if (ip.Length != 4) return string.Empty; // IPv4만 지원

        byte[] raw = {
            ip[0],
            ip[1],
            ip[2],
            ip[3],
            (byte)(port >> 8),
            (byte)(port & 0xFF)
        };
        return ToBase32(raw);
    }


    public static bool TryDecode(string code, out string ipAddress, out ushort port)
    {
        ipAddress = null;
        port = 0;

        if (!TryFromBase32(code, out byte[] raw) || raw.Length < 6) return false;

        ipAddress = $"{raw[0]}.{raw[1]}.{raw[2]}.{raw[3]}";
        port = (ushort)((raw[4] << 8) | raw[5]);

        return true;
    }


    /// <summary>
    /// 이 기기의 IPv4 주소. 어댑터가 여러 개면 첫 번째를 쓴다 -
    /// Tailscale 같은 가상 어댑터가 섞여 있으면 원하는 주소가 아닐 수 있으므로, 그럴 때는 호출부에서 직접 지정한다.
    /// </summary>
    public static string GetLocalIPv4()
    {
        foreach (IPAddress ip in Dns.GetHostEntry(Dns.GetHostName()).AddressList)
        {
            if (ip.AddressFamily == AddressFamily.InterNetwork) return ip.ToString();
        }

        return "127.0.0.1";
    }

    private static string ToBase32(byte[] data)
    {
        StringBuilder sb = new StringBuilder();
        int buffer = 0;
        int bits = 0;

        foreach (byte b in data)
        {
            buffer = (buffer << 8) | b;
            bits += 8;

            while (bits >= 5)
            {
                sb.Append(Alphabet[(buffer >> (bits - 5)) & 31]);
                bits -= 5;
            }
        }

        if (bits > 0) sb.Append(Alphabet[(buffer << (5 - bits)) & 31]);

        return sb.ToString();
    }

    private static bool TryFromBase32(string code, out byte[] data)
    {
        data = null;
        if (string.IsNullOrWhiteSpace(code)) return false;

        List<byte> bytes = new List<byte>();
        int buffer = 0;
        int bits = 0;

        foreach (char c in code.Trim().ToUpperInvariant())
        {
            int index = Alphabet.IndexOf(c);
            if (index < 0) return false; // 코드에 없는 글자가 섞여 있다.

            buffer = (buffer << 5) | index;
            bits += 5;

            if (bits >= 8)
            {
                bytes.Add((byte)((buffer >> (bits - 8)) & 0xFF));
                bits -= 8;
            }
        }

        data = bytes.ToArray();
        return true;
    }
}

