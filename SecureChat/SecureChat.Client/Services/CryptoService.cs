using System;
using System.Text;
using System.Threading.Tasks;
using Cryptography;
using Cryptography.Interfaces;

namespace SecureChat.Client.Services
{
    public static class CryptoService
    {
        public static ContextCrypto CreateContext(byte[] sharedSecretKey, string algorithm, string padding, string mode)
        {
            ISymmetricEncryptionAlgorithm algo = algorithm switch
            {
                "RC5" => new Cryptography.RC5.RC5(sharedSecretKey),
                "Serpent" => new Cryptography.Serpent.Serpent(sharedSecretKey),
                _ => throw new NotSupportedException($"Unsupported algorithm: {algorithm}")
            };

            var paddingMode = padding switch
            {
                "PKCS7" => Cryptography.PaddingMode.PaddingMode.Mode.PKCS7,
                "Zeros" => Cryptography.PaddingMode.PaddingMode.Mode.Zeros,
                "ANSIX923" => Cryptography.PaddingMode.PaddingMode.Mode.ANSI_X_923,
                "ISO10126" => Cryptography.PaddingMode.PaddingMode.Mode.ISO_10126,
                _ => Cryptography.PaddingMode.PaddingMode.Mode.PKCS7
            };

            var cipherMode = mode switch
            {
                "CBC" => Cryptography.CipherMode.CipherMode.Mode.CBC,
                "CFB" => Cryptography.CipherMode.CipherMode.Mode.CFB,
                "ECB" => Cryptography.CipherMode.CipherMode.Mode.ECB,
                "OFB" => Cryptography.CipherMode.CipherMode.Mode.OFB,
                "CTR" => Cryptography.CipherMode.CipherMode.Mode.CTR,
                "PCBC" => Cryptography.CipherMode.CipherMode.Mode.PCBC,
                "RD" => Cryptography.CipherMode.CipherMode.Mode.RD,
                _ => Cryptography.CipherMode.CipherMode.Mode.CBC
            };

            // Derive key length from algorithm constructor: RC5 expects 16 bytes, MARS expects 16 bytes as well in this implementation.
            // If sharedSecretKey is longer, truncate; if shorter, pad.
            var key = NormalizeKey(sharedSecretKey, 16);
            return new ContextCrypto(key, algo, cipherMode, paddingMode);
        }

        private static byte[] NormalizeKey(byte[] key, int length)
        {
            var normalized = new byte[length];
            if (key.Length >= length)
            {
                Array.Copy(key, normalized, length);
            }
            else
            {
                Array.Copy(key, normalized, key.Length);
                for (int i = key.Length; i < length; i++) normalized[i] = 0;
            }
            return normalized;
        }

        public static async Task<string> EncryptTextToBase64(ContextCrypto ctx, string plainText)
        {
            var bytes = Encoding.UTF8.GetBytes(plainText);
            var enc = await ctx.EncryptAsync(bytes);
            return Convert.ToBase64String(enc);
        }

        public static async Task<string> DecryptTextFromBase64(ContextCrypto ctx, string base64)
        {
            var data = Convert.FromBase64String(base64);
            var dec = await ctx.DecryptAsync(data);
            return Encoding.UTF8.GetString(dec);
        }

        public static async Task<string> EncryptBytesToBase64(ContextCrypto ctx, byte[] data)
        {
            var enc = await ctx.EncryptAsync(data);
            return Convert.ToBase64String(enc);
        }

        public static async Task<byte[]> DecryptBytesFromBase64(ContextCrypto ctx, string base64)
        {
            var data = Convert.FromBase64String(base64);
            return await ctx.DecryptAsync(data);
        }
    }
}
