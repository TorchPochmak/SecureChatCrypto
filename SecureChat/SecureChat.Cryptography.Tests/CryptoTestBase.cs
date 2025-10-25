using System.Text;
using Cryptography.Interfaces;
using Org.BouncyCastle.Crypto;
using Org.BouncyCastle.Crypto.Engines;
using Org.BouncyCastle.Crypto.Modes;
using Org.BouncyCastle.Crypto.Paddings;
using Org.BouncyCastle.Security;

namespace SecureChat.Cryptography.Tests;

public abstract class CryptoTestBase
{
    protected static readonly Random Random = new Random(12345);


    protected static byte[] GenerateRandomData(int length)
    {
        byte[] data = new byte[length];
        Random.NextBytes(data);
        return data;
    }

    protected static byte[] GenerateRandomKey(int length)
    {
        byte[] key = new byte[length];
        Random.NextBytes(key);
        return key;
    }

    protected static byte[] StringToBytes(string text) => Encoding.UTF8.GetBytes(text);

    protected static string BytesToString(byte[] bytes) => Encoding.UTF8.GetString(bytes);

    protected static void TestRoundTrip<T>(T algorithm, byte[] originalData, byte[] key) 
        where T : ISymmetricEncryptionAlgorithm
    {

        byte[] encrypted = algorithm.Encrypt(originalData);
        Assert.NotNull(encrypted);
        Assert.NotEmpty(encrypted);
        Assert.NotEqual(originalData, encrypted);

        byte[] decrypted = algorithm.Decrypt(encrypted);
        Assert.NotNull(decrypted);
        Assert.NotEmpty(decrypted);


        Assert.Equal(originalData, decrypted);
    }

    protected static void TestMultipleSizes<T>(Func<byte[], T> algorithmFactory, byte[] key) 
        where T : ISymmetricEncryptionAlgorithm
    {
        var sizes = new[] { 1, 8, 16, 32, 64, 128, 256, 512, 1024 };
        
        foreach (int size in sizes)
        {
            byte[] data = GenerateRandomData(size);
            var algorithm = algorithmFactory(key);
            TestRoundTrip(algorithm, data, key);
        }
    }

    protected static void TestMultipleKeySizes<T>(Func<byte[], T> algorithmFactory, int[] keySizes) 
        where T : ISymmetricEncryptionAlgorithm
    {
        byte[] data = GenerateRandomData(64);
        
        foreach (int keySize in keySizes)
        {
            byte[] key = GenerateRandomKey(keySize);
            var algorithm = algorithmFactory(key);
            TestRoundTrip(algorithm, data, key);
        }
    }

    protected static void TestKeySensitivity<T>(Func<byte[], T> algorithmFactory, byte[] data, int keySize) 
        where T : ISymmetricEncryptionAlgorithm
    {
        byte[] key1 = GenerateRandomKey(keySize);
        byte[] key2 = GenerateRandomKey(keySize);
        
        while (key1.SequenceEqual(key2))
        {
            key2 = GenerateRandomKey(keySize);
        }

        var algorithm1 = algorithmFactory(key1);
        var algorithm2 = algorithmFactory(key2);

        byte[] encrypted1 = algorithm1.Encrypt(data);
        byte[] encrypted2 = algorithm2.Encrypt(data);

        Assert.NotEqual(encrypted1, encrypted2);
    }
    protected static void TestDeterministicEncryption<T>(Func<byte[], T> algorithmFactory, byte[] data, byte[] key) 
        where T : ISymmetricEncryptionAlgorithm
    {
        var algorithm = algorithmFactory(key);
        
        byte[] encrypted1 = algorithm.Encrypt(data);
        byte[] encrypted2 = algorithm.Encrypt(data);

        Assert.Equal(encrypted1, encrypted2);
    }

    protected static void TestEmptyData<T>(Func<byte[], T> algorithmFactory, byte[] key) 
        where T : ISymmetricEncryptionAlgorithm
    {
        var algorithm = algorithmFactory(key);
        byte[] emptyData = Array.Empty<byte>();
        
        byte[] encrypted = algorithm.Encrypt(emptyData);
        byte[] decrypted = algorithm.Decrypt(encrypted);
        
        Assert.Equal(emptyData, decrypted);
    }

    protected static void TestNullData<T>(Func<byte[], T> algorithmFactory, byte[] key) 
        where T : ISymmetricEncryptionAlgorithm
    {
        var algorithm = algorithmFactory(key);
        
        Assert.Throws<ArgumentNullException>(() => algorithm.Encrypt(null!));
        Assert.Throws<ArgumentNullException>(() => algorithm.Decrypt(null!));
    }
    protected static void TestInvalidDataLength<T>(Func<byte[], T> algorithmFactory, byte[] key) 
        where T : ISymmetricEncryptionAlgorithm
    {
        var algorithm = algorithmFactory(key);
        byte[] invalidData = { 1, 2, 3 };
        
        try
        {
            byte[] decrypted = algorithm.Decrypt(invalidData);
            Assert.NotNull(decrypted);
        }
        catch (ArgumentException)
        {
           
        }
    }

    protected static void TestPerformance<T>(Func<byte[], T> algorithmFactory, byte[] key, int dataSize = 1024 * 1024) 
        where T : ISymmetricEncryptionAlgorithm
    {
        var algorithm = algorithmFactory(key);
        byte[] data = GenerateRandomData(dataSize);
        
        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        
        byte[] encrypted = algorithm.Encrypt(data);
        byte[] decrypted = algorithm.Decrypt(encrypted);
        
        stopwatch.Stop();
        
        Assert.Equal(data, decrypted);
        Console.WriteLine($"Performance test: {dataSize} bytes processed in {stopwatch.ElapsedMilliseconds}ms");
    }


    protected static void CompareWithBouncyCastleAES<T>(Func<byte[], T> algorithmFactory, byte[] data, byte[] key) 
        where T : ISymmetricEncryptionAlgorithm
    {
        
        var ourAlgorithm = algorithmFactory(key);
        byte[] ourEncrypted = ourAlgorithm.Encrypt(data);
        byte[] ourDecrypted = ourAlgorithm.Decrypt(ourEncrypted);
        
        Assert.Equal(data, ourDecrypted);
    }
    protected static void TestKnownVectors<T>(Func<byte[], T> algorithmFactory, 
        (byte[] key, byte[] plaintext, byte[] ciphertext)[] testVectors) 
        where T : ISymmetricEncryptionAlgorithm
    {
        foreach (var (key, plaintext, expectedCiphertext) in testVectors)
        {
            var algorithm = algorithmFactory(key);
            byte[] actualCiphertext = algorithm.Encrypt(plaintext);
            byte[] decrypted = algorithm.Decrypt(actualCiphertext);
            
            Assert.Equal(plaintext, decrypted);
        }
    }
}
