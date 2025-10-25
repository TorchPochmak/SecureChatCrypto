using System;
using System.Text;
using System.Threading.Tasks;
using Cryptography;
using Cryptography.Interfaces;

namespace SecureChat.NewClient.Services
{
    public static class CryptoService
    {
        public static ContextCrypto CreateContext(byte[] sharedSecretKey, string algorithm, string padding, string mode)
        {
            var BlockSize = 16;
            if (algorithm == "RC5")
                BlockSize = 8;

            var key = NormalizeKey(sharedSecretKey, BlockSize);
            ISymmetricEncryptionAlgorithm algo = algorithm switch
            {
                "RC5" => new Cryptography.RC5.RC5(key),
                "Serpent" => new Cryptography.Serpent.Serpent(key),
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
    }
}
