using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using Newtonsoft.Json;

namespace labsync_lan
{
    public class LanEnvelope
    {
        public int V { get; set; }
        public string Iv { get; set; }
        public string Data { get; set; }
        public string Mac { get; set; }
    }

    public static class LanCrypto
    {
        public const int CurrentVersion = 1;
        public const int MaxWireBytes = 64 * 1024;

        public static string Encrypt(string plaintext, byte[] masterKey)
        {
            if (plaintext == null)
            {
                throw new ArgumentNullException(nameof(plaintext));
            }
            if (masterKey == null || masterKey.Length < 16)
            {
                throw new ArgumentException("LAN shared secret is missing or too short.", nameof(masterKey));
            }

            byte[] encKey, macKey;
            DeriveKeys(masterKey, out encKey, out macKey);

            byte[] iv;
            byte[] cipher;
            using (var aes = Aes.Create())
            {
                aes.KeySize = 256;
                aes.Mode = CipherMode.CBC;
                aes.Padding = PaddingMode.PKCS7;
                aes.Key = encKey;
                aes.GenerateIV();
                iv = aes.IV;
                using (var encryptor = aes.CreateEncryptor())
                {
                    var plain = Encoding.UTF8.GetBytes(plaintext);
                    cipher = encryptor.TransformFinalBlock(plain, 0, plain.Length);
                }
            }

            var macInput = BuildMacInput(iv, cipher);
            byte[] mac;
            using (var hmac = new HMACSHA256(macKey))
            {
                mac = hmac.ComputeHash(macInput);
            }

            var envelope = new LanEnvelope
            {
                V = CurrentVersion,
                Iv = Convert.ToBase64String(iv),
                Data = Convert.ToBase64String(cipher),
                Mac = Convert.ToBase64String(mac),
            };

            return JsonConvert.SerializeObject(envelope);
        }

        public static bool TryDecrypt(string wire, byte[] masterKey, out string plaintext)
        {
            plaintext = null;
            if (string.IsNullOrWhiteSpace(wire) || wire.Length > MaxWireBytes || masterKey == null)
            {
                return false;
            }

            try
            {
                var envelope = JsonConvert.DeserializeObject<LanEnvelope>(wire);
                if (envelope == null || envelope.V != CurrentVersion)
                {
                    return false;
                }

                var iv = Convert.FromBase64String(envelope.Iv ?? string.Empty);
                var cipher = Convert.FromBase64String(envelope.Data ?? string.Empty);
                var suppliedMac = Convert.FromBase64String(envelope.Mac ?? string.Empty);
                if (iv.Length != 16 || suppliedMac.Length != 32 || cipher.Length == 0)
                {
                    return false;
                }

                byte[] encKey, macKey;
                DeriveKeys(masterKey, out encKey, out macKey);
                var macInput = BuildMacInput(iv, cipher);
                byte[] expectedMac;
                using (var hmac = new HMACSHA256(macKey))
                {
                    expectedMac = hmac.ComputeHash(macInput);
                }

                if (!FixedTimeEquals(expectedMac, suppliedMac))
                {
                    return false;
                }

                using (var aes = Aes.Create())
                {
                    aes.KeySize = 256;
                    aes.Mode = CipherMode.CBC;
                    aes.Padding = PaddingMode.PKCS7;
                    aes.Key = encKey;
                    aes.IV = iv;
                    using (var decryptor = aes.CreateDecryptor())
                    {
                        var plain = decryptor.TransformFinalBlock(cipher, 0, cipher.Length);
                        plaintext = Encoding.UTF8.GetString(plain);
                    }
                }
                return true;
            }
            catch
            {
                return false;
            }
        }

        private static void DeriveKeys(byte[] masterKey, out byte[] encKey, out byte[] macKey)
        {
            using (var hmac = new HMACSHA256(masterKey))
            {
                encKey = hmac.ComputeHash(Encoding.UTF8.GetBytes("LABSYNC-LAN-ENC-v1"));
                macKey = hmac.ComputeHash(Encoding.UTF8.GetBytes("LABSYNC-LAN-MAC-v1"));
            }
        }

        private static byte[] BuildMacInput(byte[] iv, byte[] cipher)
        {
            using (var ms = new MemoryStream())
            {
                ms.WriteByte(CurrentVersion);
                ms.Write(iv, 0, iv.Length);
                ms.Write(cipher, 0, cipher.Length);
                return ms.ToArray();
            }
        }

        private static bool FixedTimeEquals(byte[] left, byte[] right)
        {
            if (left == null || right == null || left.Length != right.Length)
            {
                return false;
            }

            var diff = 0;
            for (var i = 0; i < left.Length; i++)
            {
                diff |= left[i] ^ right[i];
            }
            return diff == 0;
        }
    }
}
