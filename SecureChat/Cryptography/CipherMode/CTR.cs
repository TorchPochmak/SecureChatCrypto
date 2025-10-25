using Cryptography.Interfaces;

namespace Cryptography.CipherMode;

public class CTR
{
    private static int BlockSize;
    private static int GetBlockSize(ISymmetricEncryptionAlgorithm encryptor)
    {
        return encryptor switch
        {
            RC5.RC5 _ => 8,
            Serpent.Serpent _ => 16
        };
    }
    public static byte[] EncryptCTR(byte[] data, ISymmetricEncryptionAlgorithm encryptor, byte[] IV)
    {
        BlockSize = GetBlockSize(encryptor);
        int blockCount = (data.Length + BlockSize - 1) / BlockSize;
        byte[] result = new byte[data.Length];

        Parallel.For(0, blockCount, i =>
        {
            byte[] counterBlock = new byte[BlockSize];
            Buffer.BlockCopy(IV, 0, counterBlock, 0, IV.Length);

            IncrementCounter(counterBlock, i);

            byte[] keystream = encryptor.Encrypt(counterBlock);

            int offset = i * BlockSize;
            int remainingBytes = Math.Min(BlockSize, data.Length - offset);
            for (int j = 0; j < remainingBytes; j++)
            {
                result[offset + j] = (byte)(data[offset + j] ^ keystream[j]);
            }
        });

        byte[] ciphertextWithIV = new byte[IV.Length + result.Length];
        Array.Copy(IV, 0, ciphertextWithIV, 0, IV.Length);
        Array.Copy(result, 0, ciphertextWithIV, IV.Length, result.Length);

        return ciphertextWithIV;
    }

    public static byte[] DecryptCTR(byte[] ciphertextWithIV, ISymmetricEncryptionAlgorithm encryptor)
    {
        BlockSize = GetBlockSize(encryptor);

        if (ciphertextWithIV.Length <= BlockSize)
        {
            throw new ArgumentException("Ciphertext length must be greater than the block size.");
        }

        byte[] iv = new byte[BlockSize];
        byte[] data = new byte[ciphertextWithIV.Length - BlockSize];

        Array.Copy(ciphertextWithIV, 0, iv, 0, BlockSize);
        Array.Copy(ciphertextWithIV, BlockSize, data, 0, data.Length);

        return InternalCTR(data, encryptor, iv);
    }

    private static byte[] InternalCTR(byte[] data, ISymmetricEncryptionAlgorithm encryptor, byte[] iv)
    {
        int blockCount = (data.Length + BlockSize - 1) / BlockSize;
        byte[] result = new byte[data.Length];

        Parallel.For(0, blockCount, i =>
        {
            byte[] counterBlock = new byte[BlockSize];
            Buffer.BlockCopy(iv, 0, counterBlock, 0, iv.Length);

            IncrementCounter(counterBlock, i);

            byte[] keystream = encryptor.Encrypt(counterBlock);

            int offset = i * BlockSize;
            int remainingBytes = Math.Min(BlockSize, data.Length - offset);
            for (int j = 0; j < remainingBytes; j++)
            {
                result[offset + j] = (byte)(data[offset + j] ^ keystream[j]);
            }
        });

        return result;
    }
    private static void IncrementCounter(byte[] counterBlock, int counter)
    {
        for (int j = 0; j < 4; j++)
        {
            counterBlock[counterBlock.Length - 1 - j] ^= (byte)((counter >> (j * 8)) & 0xFF);
        }
    }
}