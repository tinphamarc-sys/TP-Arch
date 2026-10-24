using System;
using System.Collections.Generic;
using System.Text;

namespace TPArch.Core.Persistence
{
    /// <summary>
    /// Chia chuỗi JSON dài thành các đoạn ngắn để lưu vào XRecord (mỗi giá trị chuỗi trong bản vẽ có giới hạn độ dài),
    /// và ghép lại khi đọc. Tách ra Core để test được ngoài AutoCAD.
    /// </summary>
    public static class PayloadChunker
    {
        /// <summary>Độ dài tối đa mỗi đoạn (ký tự). Giữ thấp để an toàn với mọi phiên bản DWG.</summary>
        public const int DefaultChunkLength = 1000;

        public static IReadOnlyList<string> Split(string payload, int chunkLength = DefaultChunkLength)
        {
            if (payload is null)
            {
                throw new ArgumentNullException(nameof(payload));
            }

            if (chunkLength < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(chunkLength));
            }

            var chunks = new List<string>();
            int index = 0;
            while (index < payload.Length)
            {
                int length = Math.Min(chunkLength, payload.Length - index);

                // Không cắt đôi một cặp surrogate (ký tự ngoài BMP).
                if (length > 1 && length < payload.Length - index && char.IsHighSurrogate(payload[index + length - 1]))
                {
                    length--;
                }

                chunks.Add(payload.Substring(index, length));
                index += length;
            }

            if (chunks.Count == 0)
            {
                chunks.Add(string.Empty);
            }

            return chunks;
        }

        public static string Join(IEnumerable<string> chunks)
        {
            if (chunks is null)
            {
                throw new ArgumentNullException(nameof(chunks));
            }

            var builder = new StringBuilder();
            foreach (string chunk in chunks)
            {
                builder.Append(chunk);
            }

            return builder.ToString();
        }
    }
}
