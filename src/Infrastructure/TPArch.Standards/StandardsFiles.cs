using System;
using System.IO;
using TPArch.Core.Abstractions;
using TPArch.Core.Settings;

namespace TPArch.Standards
{
    /// <summary>Đọc cài đặt mặc định từ thư mục standards/ cạnh DLL plugin.</summary>
    public static class StandardsFiles
    {
        public const string FolderName = "standards";

        public static string GetDirectory(string pluginDirectory) => Path.Combine(pluginDirectory, FolderName);

        /// <summary>
        /// Đọc mặc định. Thiếu thư mục / file → dùng mặc định trong code và ghi cảnh báo.
        /// File sai định dạng → ghi lỗi và dùng mặc định trong code (TP-Arch vẫn chạy được).
        /// </summary>
        public static ProjectSettings LoadDefaults(string pluginDirectory, ITpaLogger logger)
        {
            string directory = GetDirectory(pluginDirectory);
            if (!Directory.Exists(directory))
            {
                logger.Warn($"Không thấy thư mục {directory} — dùng cài đặt mặc định trong code.");
                return StandardsParser.Parse(_ => null);
            }

            try
            {
                return StandardsParser.Parse(name =>
                {
                    string path = Path.Combine(directory, name);
                    if (File.Exists(path))
                    {
                        return File.ReadAllText(path);
                    }

                    logger.Warn($"Thiếu file {path} — phần này dùng mặc định trong code.");
                    return null;
                });
            }
            catch (InvalidDataException ex)
            {
                logger.Error("File tiêu chuẩn lỗi — dùng mặc định trong code.", ex);
                return StandardsParser.Parse(_ => null);
            }
            catch (IOException ex)
            {
                logger.Error("Không đọc được thư mục standards — dùng mặc định trong code.", ex);
                return StandardsParser.Parse(_ => null);
            }
        }
    }
}
