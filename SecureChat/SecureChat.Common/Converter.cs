using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace SecureChat.Common;

public static class Converter
{
    public static string GetStringFromBytes(byte[] bytes)
    {
        if (bytes == null)
        {
            return "";
        }
        else return Encoding.UTF8.GetString(bytes);
    }

    public static byte[] GetBytes(string s)
    {
        if (string.IsNullOrWhiteSpace(s))
        {
            return new byte[0];
        }
        else return Encoding.UTF8.GetBytes(s);
    }
}
