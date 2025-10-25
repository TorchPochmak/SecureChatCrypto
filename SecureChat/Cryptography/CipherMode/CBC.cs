using Cryptography.Interfaces;

namespace Cryptography.CipherMode;

public class CBC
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

    public static byte[] EncryptCBC(byte[] data, ISymmetricEncryptionAlgorithm encryptor, byte[] IV)
    {
        BlockSize = GetBlockSize(encryptor);
        byte[] result = new byte[data.Length];
        byte[] previousBlock = IV;

        for (int i = 0; i < data.Length; i += BlockSize)
        {
            byte[] block = new byte[BlockSize];
            Array.Copy(data, i, block, 0, BlockSize);

            byte[] xoredBlock = BitManipulation.Xor(block, previousBlock);
            byte[] encryptedBlock = encryptor.Encrypt(xoredBlock);

            Array.Copy(encryptedBlock, 0, result, i, BlockSize);
            previousBlock = encryptedBlock;
        }

        byte[] resultWithIV = new byte[result.Length + BlockSize];
        Array.Copy(result, 0, resultWithIV, 0, result.Length);
        Array.Copy(IV, 0, resultWithIV, result.Length, BlockSize);

        return resultWithIV;
    }

    public static byte[] DecryptCBC(byte[] data, ISymmetricEncryptionAlgorithm encryptor)
    {
        BlockSize = GetBlockSize(encryptor);

        if (data.Length < BlockSize)
        {
            throw new ArgumentException("Data length must be at least the length of a block size plus an IV.");
        }

        byte[] result = new byte[data.Length - BlockSize];
        byte[] iv = new byte[BlockSize];

        Array.Copy(data, data.Length - BlockSize, iv, 0, BlockSize);

        byte[] previousBlock = iv;

        for (int i = 0; i < data.Length - BlockSize; i += BlockSize)
        {
            byte[] block = new byte[BlockSize];
            Array.Copy(data, i, block, 0, BlockSize);

            byte[] decryptedBlock = encryptor.Decrypt(block);

            byte[] xoredBlock = BitManipulation.Xor(decryptedBlock, previousBlock);

            Array.Copy(xoredBlock, 0, result, i, BlockSize);
            previousBlock = block;
        }

        return result;
    }
}