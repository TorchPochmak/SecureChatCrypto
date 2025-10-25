using Cryptography.Interfaces;

namespace Cryptography.CipherMode;

public class OFB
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

    public static byte[] EncryptOFB(byte[] data, ISymmetricEncryptionAlgorithm encryptor, byte[] IV)
    {
        BlockSize = GetBlockSize(encryptor);
        byte[] result = new byte[data.Length];
        byte[] previousBlock = IV;

        for (int i = 0; i < data.Length; i += BlockSize)
        {
            previousBlock = encryptor.Encrypt(previousBlock);
            byte[] block = new byte[BlockSize];
            int blockSizeActual = Math.Min(BlockSize, data.Length - i);

            Array.Copy(data, i, block, 0, blockSizeActual);
            byte[] xoredBlock = BitManipulation.Xor(block, previousBlock);

            Array.Copy(xoredBlock, 0, result, i, blockSizeActual);
        }

        byte[] ciphertextWithIV = new byte[IV.Length + result.Length];
        Array.Copy(IV, 0, ciphertextWithIV, 0, IV.Length);
        Array.Copy(result, 0, ciphertextWithIV, IV.Length, result.Length);

        return ciphertextWithIV;
    }

    public static byte[] DecryptOFB(byte[] ciphertextWithIV, ISymmetricEncryptionAlgorithm encryptor)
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

        byte[] result = new byte[data.Length];
        byte[] previousBlock = iv;

        for (int i = 0; i < data.Length; i += BlockSize)
        {
            previousBlock = encryptor.Encrypt(previousBlock);
            byte[] block = new byte[BlockSize];
            int blockSizeActual = Math.Min(BlockSize, data.Length - i);

            Array.Copy(data, i, block, 0, blockSizeActual);
            byte[] xoredBlock = BitManipulation.Xor(block, previousBlock);

            Array.Copy(xoredBlock, 0, result, i, blockSizeActual);
        }

        return result;
    }
}