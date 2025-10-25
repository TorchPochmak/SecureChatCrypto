using Cryptography;
using Cryptography.CipherMode;
using Cryptography.Interfaces;
using Cryptography.PaddingMode;
using Cryptography.RC5;
using Cryptography.Serpent;
using Org.BouncyCastle.Crypto;
using Org.BouncyCastle.Crypto.Engines;
using Org.BouncyCastle.Crypto.Modes;
using Org.BouncyCastle.Crypto.Paddings;
using Org.BouncyCastle.Security;
using System.Text;
using static System.Net.Mime.MediaTypeNames;

namespace SecureChat.Cryptography.Tests;

public class AlgorithmComparisonTests : CryptoTestBase
{
    public static IEnumerable<object[]> GetTestData()
    {
        PaddingMode.Mode[] PaddingModes = new[]
        {
            PaddingMode.Mode.PKCS7,
            PaddingMode.Mode.Zeros,
            PaddingMode.Mode.ISO_10126,
            PaddingMode.Mode.ANSI_X_923
        };

        CipherMode.Mode[] CipherModes = new[]
        {
            CipherMode.Mode.CBC,
            CipherMode.Mode.CFB,
            CipherMode.Mode.CTR,
            CipherMode.Mode.ECB,
            CipherMode.Mode.OFB,
            CipherMode.Mode.PCBC,
            CipherMode.Mode.RD
        };
        string[] TestStrings = new[]
        {
            "Hello, World!",
            "This is a test message for cryptographic algorithms.",
            "Short",
            "A very long message that contains multiple words and should test the encryption and decryption capabilities of our algorithms thoroughly.",
            "Special chars: !@#$%^&*()_+-=[]{}|;':\",./<>?",
            "Unicode: 你好世界 🌍",
            "Numbers: 1234567890",
            "Mixed: Hello123!@#",
            "KOKKKKKKOKOKKKOKOKOKKOKOKO",
            "",
            "ioaioioaiao IIAOAI",
            "A very long message that contains multiple words and should test the encryption " +
            "and decryption capabilities of our algorithms thoroughly.A very long message that " +
            "contains multiple words and should test the encryption and decryption capabilities of o" +
            "ur algorithms thoroughly.A very long message that contains multiple words and should test the e" +
            "ncryption and decryption capabilities of our algorithms thoroughly."
        };
        
        
        var algorithms = new[] { "RC5", "Serpent" };
        
        foreach (var algo in algorithms)
        foreach (var padding in PaddingModes)
        foreach (var mode in CipherModes)
        foreach (var text in TestStrings)
        {
            yield return new object[] { algo, padding, mode, text };
        }
    }

    [Theory]
    [MemberData(nameof(GetTestData))]
    public void CryptoTest(string algorithm, PaddingMode.Mode padding, CipherMode.Mode cipher, string text)
    {
        byte[] key = algorithm switch
        {
            "RC5" => GenerateRandomKey(8),   
            "Serpent" => GenerateRandomKey(16), 
            _ => throw new NotImplementedException()
        };

        ISymmetricEncryptionAlgorithm encryptor = algorithm switch
        {
            "RC5" => new RC5(key),
            "Serpent" => new Serpent(key),
            _ => throw new NotImplementedException()
        };

        var ctx = new ContextCrypto(key, encryptor, cipher, padding);
        var cipherText = ctx.Encrypt(StringToBytes(text));
        
        var ctx2 = new ContextCrypto(key, encryptor, cipher, padding);
        var decrypted = ctx2.Decrypt(cipherText);

        if (text != "")
            Assert.NotEqual(cipherText, decrypted);
        Assert.Equal(text, BytesToString(decrypted));
    }
}
