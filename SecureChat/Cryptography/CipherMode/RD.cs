using System.Security.Cryptography;
using Cryptography.Interfaces;

namespace Cryptography.CipherMode;

public class RD
{
    private static int GetBlockSize(ISymmetricEncryptionAlgorithm encryptor)
    {
        return encryptor switch
        {
            RC5.RC5 _ => 8,
            Serpent.Serpent _ => 16,
            _ => throw new ArgumentException("Unsupported algorithm type")
        };
    }

    public static byte[] EncryptRD(byte[] data, ISymmetricEncryptionAlgorithm encryptor, byte[] IV)
    {
        if (data == null)
            throw new ArgumentNullException(nameof(data));
        if (IV == null)
            throw new ArgumentNullException(nameof(IV));

        var blockSize = GetBlockSize(encryptor);
        if (IV.Length != blockSize)
            throw new ArgumentException($"IV length must be {blockSize} bytes");
        if (data.Length % blockSize != 0)
            throw new ArgumentException("Input length must be a multiple of block size");

        byte[] result = new byte[data.Length];
        byte[] deltas = new byte[data.Length];
        byte[] previousCipher = (byte[])IV.Clone();
        byte[] previousBlock = new byte[blockSize];

        using (var rng = RandomNumberGenerator.Create())
        {
            for (int i = 0; i < data.Length; i += blockSize)
            {
                byte[] block = new byte[blockSize];
                Buffer.BlockCopy(data, i, block, 0, blockSize);

                byte[] delta = new byte[blockSize];
                rng.GetBytes(delta);
                Buffer.BlockCopy(delta, 0, deltas, i, blockSize);

                byte[] withPrevBlock = BitManipulation.Xor(block, previousBlock);
                byte[] withDelta = BitManipulation.Xor(withPrevBlock, delta);
                byte[] withPrevCipher = BitManipulation.Xor(withDelta, previousCipher);

                byte[] encrypted = encryptor.Encrypt(withPrevCipher);
                Buffer.BlockCopy(encrypted, 0, result, i, blockSize);
                
                Buffer.BlockCopy(block, 0, previousBlock, 0, blockSize);
                Buffer.BlockCopy(encrypted, 0, previousCipher, 0, blockSize);
            }
        }

        byte[] finalResult = new byte[result.Length + deltas.Length + IV.Length];
        Buffer.BlockCopy(result, 0, finalResult, 0, result.Length);
        Buffer.BlockCopy(deltas, 0, finalResult, result.Length, deltas.Length);
        Buffer.BlockCopy(IV, 0, finalResult, result.Length + deltas.Length, IV.Length);

        return finalResult;
    }

    public static byte[] DecryptRD(byte[] ciphertextWithIVAndDeltas, ISymmetricEncryptionAlgorithm encryptor)
    {
        if (ciphertextWithIVAndDeltas == null)
            throw new ArgumentNullException(nameof(ciphertextWithIVAndDeltas));

        var blockSize = GetBlockSize(encryptor);
        if (ciphertextWithIVAndDeltas.Length < blockSize * 3)
            throw new ArgumentException("Ciphertext too short - must include data, deltas, and IV");
        if (ciphertextWithIVAndDeltas.Length % blockSize != 0)
            throw new ArgumentException("Invalid ciphertext length");

        int dataLength = (ciphertextWithIVAndDeltas.Length - blockSize) / 2;
        byte[] encrypted = new byte[dataLength];
        byte[] deltas = new byte[dataLength];
        byte[] iv = new byte[blockSize];

        Buffer.BlockCopy(ciphertextWithIVAndDeltas, 0, encrypted, 0, dataLength);
        Buffer.BlockCopy(ciphertextWithIVAndDeltas, dataLength, deltas, 0, dataLength);
        Buffer.BlockCopy(ciphertextWithIVAndDeltas, dataLength * 2, iv, 0, blockSize);

        byte[] result = new byte[dataLength];
        byte[] previousCipher = (byte[])iv.Clone();
        byte[] previousBlock = new byte[blockSize];

        for (int i = 0; i < dataLength; i += blockSize)
        {
            byte[] block = new byte[blockSize];
            byte[] delta = new byte[blockSize];
            Buffer.BlockCopy(encrypted, i, block, 0, blockSize);
            Buffer.BlockCopy(deltas, i, delta, 0, blockSize);

            byte[] decrypted = encryptor.Decrypt(block);
            byte[] withoutPrevCipher = BitManipulation.Xor(decrypted, previousCipher);
            byte[] withoutDelta = BitManipulation.Xor(withoutPrevCipher, delta);
            byte[] plaintext = BitManipulation.Xor(withoutDelta, previousBlock);
            
            Buffer.BlockCopy(plaintext, 0, result, i, blockSize);

            Buffer.BlockCopy(plaintext, 0, previousBlock, 0, blockSize);
            Buffer.BlockCopy(block, 0, previousCipher, 0, blockSize);
        }

        return result;
    }
}