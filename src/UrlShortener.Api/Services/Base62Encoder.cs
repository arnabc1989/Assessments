namespace UrlShortener.Api.Services
{
    /// <summary>
    /// Base62 encode/decode helper implementing the classic TinyURL/Bitly-style short-URL
    /// algorithm: a globally unique, monotonically increasing numeric ID is encoded into a
    /// compact alphanumeric alias (and can be decoded back to the original ID if ever needed
    /// for direct lookups), instead of relying on randomly generated codes with collision
    /// retries.
    /// </summary>
    public static class Base62Encoder
    {
        private const string Alphabet = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz";

        /// <summary>Encodes a non-negative integer ID into a Base62 string.</summary>
        public static string Encode(long value)
        {
            if (value < 0)
                throw new ArgumentOutOfRangeException(nameof(value), "Value must be non-negative.");

            if (value == 0)
                return Alphabet[0].ToString();

            Span<char> buffer = stackalloc char[11]; // long.MaxValue fits in 11 base62 digits
            int index = buffer.Length;

            while (value > 0)
            {
                buffer[--index] = Alphabet[(int)(value % 62)];
                value /= 62;
            }

            return new string(buffer[index..]);
        }

        /// <summary>Decodes a Base62 string back into its original numeric ID.</summary>
        public static long Decode(string alias)
        {
            if (string.IsNullOrEmpty(alias))
                throw new ArgumentException("Alias must not be empty.", nameof(alias));

            long value = 0;
            foreach (char c in alias)
            {
                int digit = Alphabet.IndexOf(c);
                if (digit < 0)
                    throw new ArgumentException($"Alias contains a non-Base62 character: '{c}'.", nameof(alias));

                value = (value * 62) + digit;
            }

            return value;
        }
    }
}
