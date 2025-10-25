using System;
using System.Numerics;
using Cryptography.Interfaces;

namespace Cryptography.Serpent
{
    public class Serpent : ISymmetricEncryptionAlgorithm
    {
        private const int BlockSize = 16;
        private const int Rounds = 32;
        
        private static readonly int[][] SBoxes = {
            new int[] {  3,  8, 15,  1, 10,  6,  5, 11, 14, 13,  4,  2,  7,  0,  9, 12 },
            new int[] { 15, 12,  2,  7,  9,  0,  5, 10,  1, 11, 14,  8,  6, 13,  3,  4 },
            new int[] {  8,  6,  7,  9,  3, 12, 10, 15, 13,  1, 14,  4,  0, 11,  5,  2 },
            new int[] {  0, 15, 11,  8, 12,  9,  6,  3, 13,  1,  2,  4, 10,  7,  5, 14 },
            new int[] {  1, 15,  8,  3, 12,  0, 11,  6,  2,  5,  4, 10,  9, 14,  7, 13 },
            new int[] { 15,  5,  2, 11,  4, 10,  9, 12,  0,  3, 14,  8, 13,  6,  7,  1 },
            new int[] {  7,  2, 12,  5,  8,  4,  6, 11, 14,  9,  1, 15, 13,  3, 10,  0 },
            new int[] {  1, 13, 15,  0, 14,  8,  2, 11,  7,  4, 12, 10,  9,  3,  5,  6 }
        };
        private static readonly int[][] InvSBoxes = {
            new int[] { 13,  3, 11,  0, 10,  6,  5, 12,  1, 14,  4,  7, 15,  9,  8,  2 },
            new int[] {  5,  8,  2, 14, 15,  6, 12,  3, 11,  4,  7,  9,  1, 13, 10,  0 },
            new int[] { 12,  9, 15,  4, 11, 14,  1,  2,  0,  3,  6, 13,  5,  8, 10,  7 },
            new int[] {  0,  9, 10,  7, 11, 14,  6, 13,  3,  5, 12,  2,  4,  8, 15,  1 },
            new int[] {  5,  0,  8,  3, 10,  9,  7, 14,  2, 12, 11,  6,  4, 15, 13,  1 },
            new int[] {  8, 15,  2,  9,  4,  1, 13, 14, 11,  6,  5,  3,  7, 12, 10,  0 },
            new int[] { 15, 10,  1, 13,  5,  3,  6,  0,  4,  9, 14,  7,  2, 12,  8, 11 },
            new int[] {  3,  0,  6, 13,  9, 14, 15,  8,  5, 12, 11,  7, 10,  1,  4,  2 }
        };
        private readonly int[][] roundKeys;

        public Serpent(byte[] key)
        {
            roundKeys = KeySchedule(key);
        }

        public byte[] Encrypt(byte[] data)
        {
            if (data.Length != BlockSize)
                throw new ArgumentException("Serpent must handle 16 bytes");
            int[] x = BytesToIntsLE(data);
            for (int i = 0; i < 31; ++i)
            {
                XorInPlace(x, roundKeys[i]);
                ExecuteSBox(x, SBoxes[i % SBoxes.Length]);
                ExecuteLinearTransformation(x);
            }
            XorInPlace(x, roundKeys[31]);
            ExecuteSBox(x, SBoxes[7]);
            XorInPlace(x, roundKeys[32]);

            byte[] encrypted = IntsToBytesLE(x);

            return encrypted;
        }

        public byte[] Decrypt(byte[] data)
        {
            int[] x = BytesToIntsLE(data);
            XorInPlace(x, roundKeys[32]);
            ExecuteSBox(x, InvSBoxes[7]);
            XorInPlace(x, roundKeys[31]);
            for (int i = 30; i >= 0; --i)
            {
                ExecuteInvLinearTransformation(x);
                ExecuteSBox(x, InvSBoxes[i % InvSBoxes.Length]);
                XorInPlace(x, roundKeys[i]);
            }

            byte[] decrypted = IntsToBytesLE(x);

            return decrypted;
        }

        private static int[][] KeySchedule(byte[] key)
        {
            if (key == null || key.Length != 16)
                throw new ArgumentException("Serpent key scheduler requires a 128-bit (16-byte) key");
            const int PHI = unchecked((int)0x9E3779B9);
            int[] k = new int[16];

            for (int i = 0; i < key.Length / 4; ++i)
                k[i] = BitConverter.ToInt32(key, i * 4);
            for (int i = key.Length / 4; i < 16; ++i)
                k[i] = 0;

            int padIndex = key.Length / 4;
            if (key.Length != 32 && padIndex < k.Length)
                k[padIndex] = 1;
            for (int i = 8; i < 16; i++)
            {
                k[i] = k[i-8] ^ k[i-5] ^ k[i-3] ^ k[i-1] ^ PHI ^ (i-8);
                k[i] = (int)BitOperations.RotateLeft((uint)k[i], 11);
            }
            int[] preKeys = new int[132];
            if (k.Length >= 16)
                Array.Copy(k, 8, preKeys, 0, 8);
            else
                Array.Copy(k, Math.Min(8, k.Length - 8), preKeys, 0, Math.Min(8, k.Length - 8));
            for (int i = 8; i < preKeys.Length; i++)
            {
                preKeys[i] = preKeys[i-8] ^ preKeys[i-5] ^ preKeys[i-3] ^ preKeys[i-1] ^ PHI ^ i;
                preKeys[i] = (int)BitOperations.RotateLeft((uint)preKeys[i], 11);
            }
            int[] tmp = new int[4];
            for (int i = 0; i < preKeys.Length / 4; ++i)
            {
                int copyLen = Math.Min(4, preKeys.Length - 4*i);
                Array.Clear(tmp, 0, 4);
                Array.Copy(preKeys, 4*i, tmp, 0, copyLen);
                int sboxIndex = ((3 - i) % SBoxes.Length + SBoxes.Length) % SBoxes.Length;
                ExecuteSBox(tmp, SBoxes[sboxIndex]);
                Array.Copy(tmp, 0, preKeys, 4*i, copyLen);
            }
            int[][] keys = new int[33][];
            for (int i = 0; i < keys.Length; ++i)
            {
                keys[i] = new int[4];
                Array.Copy(preKeys, 4*i, keys[i], 0, 4);
            }
            return keys;
        }

        private static void ExecuteSBox(int[] x, int[] sBox)
        {
            for (int i = 0; i < 32; ++i)
            {
                int x0Bit = (x[0] >> (31 - i)) & 1;
                int x1Bit = (x[1] >> (31 - i)) & 1;
                int x2Bit = (x[2] >> (31 - i)) & 1;
                int x3Bit = (x[3] >> (31 - i)) & 1;
                int keyBits = x0Bit | (x1Bit << 1) | (x2Bit << 2) | (x3Bit << 3);
                int val = sBox[keyBits];
                for (int j = 0; j < 4; ++j)
                {
                    x[j] &= ~(1 << (31 - i));
                    x[j] |= ((val >> j) & 1) << (31 - i);
                }
            }
        }

        private static void ExecuteLinearTransformation(int[] x)
        {
            x[0] = (int)BitOperations.RotateLeft((uint)x[0], 13);
            x[2] = (int)BitOperations.RotateLeft((uint)x[2], 3);
            x[1] = x[1] ^ x[0] ^ x[2];
            x[3] = x[3] ^ x[2] ^ (x[0] << 3);
            x[1] = (int)BitOperations.RotateLeft((uint)x[1], 1);
            x[3] = (int)BitOperations.RotateLeft((uint)x[3], 7);
            x[0] = x[0] ^ x[1] ^ x[3];
            x[2] = x[2]^ x[3] ^ (x[1] << 7);
            x[0] = (int)BitOperations.RotateLeft((uint)x[0], 5);
            x[2] = (int)BitOperations.RotateLeft((uint)x[2], 22);
        }
        private static void ExecuteInvLinearTransformation(int[] x)
        {
            x[0] = (int)BitOperations.RotateRight((uint)x[0], 5);
            x[2] = (int)BitOperations.RotateRight((uint)x[2], 22);
            x[0] = x[0] ^ x[1] ^ x[3];
            x[2] = x[2]^ x[3] ^ (x[1] << 7);
            x[1] = (int)BitOperations.RotateRight((uint)x[1], 1);
            x[3] = (int)BitOperations.RotateRight((uint)x[3], 7);
            x[1] = x[1] ^ x[0] ^ x[2];
            x[3] = x[3] ^ x[2] ^ (x[0] << 3);
            x[0] = (int)BitOperations.RotateRight((uint)x[0], 13);
            x[2] = (int)BitOperations.RotateRight((uint)x[2], 3);
        }
        private static void XorInPlace(int[] a, int[] b) { for (int i = 0; i < a.Length; i++) a[i] ^= b[i]; }
        private static int[] BytesToIntsLE(byte[] b) { var i = new int[4]; for (int n = 0; n < 4; n++) i[n] = BitConverter.ToInt32(b, n * 4); return i; }
        private static byte[] IntsToBytesLE(int[] i) { var b = new byte[16]; for (int n = 0; n < 4; n++) Array.Copy(BitConverter.GetBytes(i[n]), 0, b, n * 4, 4); return b; }
    }
}
