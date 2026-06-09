// File: Services/MessageEncryptionService.cs
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace HuitWorks.WebAPI.Services
{
    public sealed class ConversationEncryptionOptions
    {
        public string Key { get; set; } = string.Empty;
    }

    public interface IMessageEncryptionService
    {
        string? Encrypt(string? plainText);
        string? Decrypt(string? cipherText);
    }

    public sealed class MessageEncryptionService : IMessageEncryptionService
    {
        private readonly byte[] _key;
        private readonly ILogger<MessageEncryptionService> _logger;
        private const int IvLength = 16; // AES block size (128-bit)

        public MessageEncryptionService(IOptions<ConversationEncryptionOptions> options, ILogger<MessageEncryptionService> logger)
        {
            _logger = logger;
            if (options == null || options.Value == null || string.IsNullOrWhiteSpace(options.Value.Key))
            {
                throw new InvalidOperationException("Conversation encryption key is missing in configuration.");
            }
            try
            {
                _key = Convert.FromBase64String(options.Value.Key);
            }
            catch (FormatException ex)
            {
                throw new InvalidOperationException("Conversation encryption key must be Base64 encoded.", ex);
            }

            if (_key.Length != 16 && _key.Length != 24 && _key.Length != 32)
            {
                throw new InvalidOperationException("Conversation encryption key must be 128, 192, hoặc 256-bit (16/24/32 bytes).");
            }
        }

        public string? Encrypt(string? plainText)
        {
            if (string.IsNullOrEmpty(plainText))
                return plainText;

            using var aes = Aes.Create();
            aes.Key = _key;
            aes.GenerateIV();
            aes.Mode = CipherMode.CBC;
            aes.Padding = PaddingMode.PKCS7;

            var encryptor = aes.CreateEncryptor();
            var plainBytes = Encoding.UTF8.GetBytes(plainText);
            var cipherBytes = encryptor.TransformFinalBlock(plainBytes, 0, plainBytes.Length);

            var combined = new byte[IvLength + cipherBytes.Length];
            Buffer.BlockCopy(aes.IV, 0, combined, 0, IvLength);
            Buffer.BlockCopy(cipherBytes, 0, combined, IvLength, cipherBytes.Length);

            return Convert.ToBase64String(combined);
        }

        public string? Decrypt(string? cipherText)
        {
            if (string.IsNullOrEmpty(cipherText))
                return cipherText;

            try
            {
                var combined = Convert.FromBase64String(cipherText);
                if (combined.Length <= IvLength)
                {
                    _logger.LogWarning("Cipher text length invalid. Returning raw string.");
                    return cipherText;
                }

                var iv = new byte[IvLength];
                var cipherBytes = new byte[combined.Length - IvLength];
                Buffer.BlockCopy(combined, 0, iv, 0, IvLength);
                Buffer.BlockCopy(combined, IvLength, cipherBytes, 0, cipherBytes.Length);

                using var aes = Aes.Create();
                aes.Key = _key;
                aes.IV = iv;
                aes.Mode = CipherMode.CBC;
                aes.Padding = PaddingMode.PKCS7;

                var decryptor = aes.CreateDecryptor();
                var plainBytes = decryptor.TransformFinalBlock(cipherBytes, 0, cipherBytes.Length);
                return Encoding.UTF8.GetString(plainBytes);
            }
            catch (FormatException)
            {
                // Nội dung cũ chưa mã hóa - trả lại y nguyên để tránh crash
                return cipherText;
            }
            catch (CryptographicException ex)
            {
                _logger.LogError(ex, "Không thể giải mã message content.");
                return cipherText;
            }
        }
    }
}
