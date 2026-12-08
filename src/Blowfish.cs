using System;
using System.Numerics;

namespace CalamityLauncher
{
    /// <summary>
    /// Blowfish block cipher (Bruce Schneier, 1993; unpatented, public domain algorithm).
    /// The initial P-array and S-boxes are the fractional hexadecimal digits of pi. They are
    /// computed once at first use instead of being stored as a 4 KB table.
    /// </summary>
    internal sealed class Blowfish
    {
        private const int Rounds = 16;
        private static uint[] piWords;

        private readonly uint[] p = new uint[Rounds + 2];
        private readonly uint[] s = new uint[4 * 256];

        public Blowfish(byte[] key)
        {
            if (key == null || key.Length == 0) throw new ArgumentException("key");

            uint[] pi = GetPiWords();
            Array.Copy(pi, 0, p, 0, p.Length);
            Array.Copy(pi, p.Length, s, 0, s.Length);

            int k = 0;
            for (int i = 0; i < p.Length; i++)
            {
                uint data = 0;
                for (int n = 0; n < 4; n++)
                {
                    data = (data << 8) | key[k];
                    k = (k + 1) % key.Length;
                }
                p[i] ^= data;
            }

            uint l = 0, r = 0;
            for (int i = 0; i < p.Length; i += 2)
            {
                Encipher(ref l, ref r);
                p[i] = l;
                p[i + 1] = r;
            }
            for (int i = 0; i < s.Length; i += 2)
            {
                Encipher(ref l, ref r);
                s[i] = l;
                s[i + 1] = r;
            }
        }

        private uint F(uint x)
        {
            return ((s[x >> 24] + s[256 + ((x >> 16) & 0xFF)]) ^ s[512 + ((x >> 8) & 0xFF)]) + s[768 + (x & 0xFF)];
        }

        public void Encipher(ref uint left, ref uint right)
        {
            uint l = left, r = right;
            for (int i = 0; i < Rounds; i++)
            {
                l ^= p[i];
                r ^= F(l);
                uint t = l; l = r; r = t;
            }
            uint u = l; l = r; r = u;
            r ^= p[Rounds];
            l ^= p[Rounds + 1];
            left = l;
            right = r;
        }

        public void Decipher(ref uint left, ref uint right)
        {
            uint l = left, r = right;
            for (int i = Rounds + 1; i > 1; i--)
            {
                l ^= p[i];
                r ^= F(l);
                uint t = l; l = r; r = t;
            }
            uint u = l; l = r; r = u;
            r ^= p[1];
            l ^= p[0];
            left = l;
            right = r;
        }

        /// <summary>
        /// Enciphers every complete 8-byte block of the buffer in place. Each block is read as two
        /// little-endian 32-bit words, which is how the 1.x client reads its launch argument.
        /// Trailing bytes that do not fill a block are left as they are.
        /// </summary>
        public void EncipherLittleEndian(byte[] buffer)
        {
            for (int i = 0; i + 8 <= buffer.Length; i += 8)
            {
                uint l = BitConverter.ToUInt32(buffer, i);
                uint r = BitConverter.ToUInt32(buffer, i + 4);
                Encipher(ref l, ref r);
                Buffer.BlockCopy(BitConverter.GetBytes(l), 0, buffer, i, 4);
                Buffer.BlockCopy(BitConverter.GetBytes(r), 0, buffer, i + 4, 4);
            }
        }

        public void DecipherLittleEndian(byte[] buffer)
        {
            for (int i = 0; i + 8 <= buffer.Length; i += 8)
            {
                uint l = BitConverter.ToUInt32(buffer, i);
                uint r = BitConverter.ToUInt32(buffer, i + 4);
                Decipher(ref l, ref r);
                Buffer.BlockCopy(BitConverter.GetBytes(l), 0, buffer, i, 4);
                Buffer.BlockCopy(BitConverter.GetBytes(r), 0, buffer, i + 4, 4);
            }
        }

        /// <summary>The first 1042 32-bit words of the fractional part of pi.</summary>
        private static uint[] GetPiWords()
        {
            if (piWords != null) return piWords;

            const int words = Rounds + 2 + 4 * 256;
            const int guardBits = 64;
            int bits = words * 32 + guardBits;

            // Machin: pi = 16 atan(1/5) - 4 atan(1/239), in fixed point with "bits" fractional bits.
            BigInteger pi = 16 * ArcTanInverse(5, bits) - 4 * ArcTanInverse(239, bits);
            BigInteger fraction = (pi - (new BigInteger(3) << bits)) >> guardBits;

            uint[] result = new uint[words];
            BigInteger mask = new BigInteger(0xFFFFFFFFu);
            for (int i = words - 1; i >= 0; i--)
            {
                result[i] = (uint)(fraction & mask);
                fraction >>= 32;
            }
            if (result[0] != 0x243F6A88u) throw new InvalidOperationException("Blowfish table self-check failed.");

            piWords = result;
            return result;
        }

        private static BigInteger ArcTanInverse(int x, int bits)
        {
            BigInteger power = (BigInteger.One << bits) / x;
            BigInteger sum = power;
            int xSquared = x * x;
            for (int n = 3; ; n += 2)
            {
                power /= xSquared;
                if (power.IsZero) break;
                BigInteger term = power / n;
                if ((n & 2) != 0) sum -= term; else sum += term;
            }
            return sum;
        }

        /// <summary>Checks the implementation against a published test vector.</summary>
        public static bool SelfTest()
        {
            // Key 0000000000000000, plaintext 0000000000000000 -> ciphertext 4EF997456198DD78.
            Blowfish bf = new Blowfish(new byte[8]);
            uint l = 0, r = 0;
            bf.Encipher(ref l, ref r);
            if (l != 0x4EF99745u || r != 0x6198DD78u) return false;
            bf.Decipher(ref l, ref r);
            return l == 0 && r == 0;
        }
    }
}
