using System.Security.Cryptography;
using Cryptography.CipherMode;
using Cryptography.Interfaces;

namespace Cryptography;

public class ContextCrypto
{
    private readonly ISymmetricEncryptionAlgorithm _encryptor;
    private readonly CipherMode.CipherMode.Mode _cipherMode;
    private readonly PaddingMode.PaddingMode.Mode _paddingMode;
    private readonly int BlockSize;
    private byte[] _IV;

    public ContextCrypto(byte[] key, ISymmetricEncryptionAlgorithm encryptor,
        CipherMode.CipherMode.Mode cipherMode,
        PaddingMode.PaddingMode.Mode paddingMode,
        byte[]? iv = null)
    {
        BlockSize = encryptor switch
        {
            RC5.RC5 _ => 8,
            Serpent.Serpent _ => 16,
            _ => throw new NotImplementedException()
        };


        _cipherMode = cipherMode;
        _paddingMode = paddingMode;
        _encryptor = encryptor;

        _IV = iv ?? GenerateIV();
    }

    private byte[] GenerateIV()
    {
        return BitManipulation.Generate(BlockSize);
    }

    public byte[] GetIV() => _IV;

    public byte[] Encrypt(byte[] data)
    {
        if (data == null || data.Length == 0)
            return Array.Empty<byte>();

        var paddedData = PaddingMode.PaddingMode.ApplyPadding(data, BlockSize, _paddingMode);
        var encrypted = EncryptData(paddedData);

        return encrypted;
    }

    private byte[] EncryptData(byte[] data)
    {
        return _cipherMode switch
        {
            CipherMode.CipherMode.Mode.RD => RD.EncryptRD(data, _encryptor, _IV),
            CipherMode.CipherMode.Mode.ECB => ECB.EncryptECB(data, _encryptor),
            CipherMode.CipherMode.Mode.CBC => CBC.EncryptCBC(data, _encryptor, _IV),
            CipherMode.CipherMode.Mode.CFB => CFB.EncryptCFB(data, _encryptor, _IV),
            CipherMode.CipherMode.Mode.OFB => OFB.EncryptOFB(data, _encryptor, _IV),
            CipherMode.CipherMode.Mode.PCBC => PCBC.EncryptPCBC(data, _encryptor, _IV),
            CipherMode.CipherMode.Mode.CTR => CTR.EncryptCTR(data, _encryptor, _IV),
            CipherMode.CipherMode.Mode.NONE => _encryptor.Encrypt(data),
            _ => throw new NotSupportedException()
        };
    }

    public byte[] Decrypt(byte[] data)
    {
        if (data == null || data.Length == 0)
            return Array.Empty<byte>();

        var decryptedPadded = DecryptData(data);
        return PaddingMode.PaddingMode.DeletePadding(decryptedPadded, _paddingMode);
    }

    private byte[] DecryptData(byte[] data)
    {
        byte[] decryptedData = _cipherMode switch
        {
            CipherMode.CipherMode.Mode.ECB => ECB.DecryptECB(data, _encryptor),
            CipherMode.CipherMode.Mode.CBC => CBC.DecryptCBC(data, _encryptor),
            CipherMode.CipherMode.Mode.CFB => CFB.DecryptCFB(data, _encryptor),
            CipherMode.CipherMode.Mode.OFB => OFB.DecryptOFB(data, _encryptor),
            CipherMode.CipherMode.Mode.PCBC => PCBC.DecryptPCBC(data, _encryptor),
            CipherMode.CipherMode.Mode.RD => RD.DecryptRD(data, _encryptor),
            CipherMode.CipherMode.Mode.CTR => CTR.DecryptCTR(data, _encryptor),
            CipherMode.CipherMode.Mode.NONE => _encryptor.Decrypt(data),
            _ => throw new NotSupportedException()
        };

        return decryptedData;
    }
}