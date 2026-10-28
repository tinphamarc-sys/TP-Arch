using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Media;
using TPArch.Core.Hatching;

namespace TPArch.UI.Hatching
{
    /// <summary>
    /// Danh sách mẫu hatch + ảnh xem trước dùng chung cho mọi tab. Module (vd. Cài đặt) gán <see cref="Provider"/>
    /// (đọc acad.pat / acadiso.pat qua lớp Cad) lúc khởi tạo.
    /// - <see cref="Patterns"/> đọc trên luồng giao diện (Provider gọi AutoCAD API).
    /// - Ảnh được vẽ sẵn ở luồng nền bằng <see cref="WarmUpAsync"/> (gọi khi tab Cài đặt hiện) để bảng chọn mở ngay.
    /// </summary>
    public static class HatchPreviewCache
    {
        private static readonly ConcurrentDictionary<string, ImageSource?> Images =
            new ConcurrentDictionary<string, ImageSource?>(StringComparer.OrdinalIgnoreCase);

        private static readonly ConcurrentDictionary<string, Brush?> BrushCache =
            new ConcurrentDictionary<string, Brush?>(StringComparer.OrdinalIgnoreCase);

        private static IReadOnlyList<HatchPattern>? _patterns;
        private static Task? _warmUp;

        /// <summary>Hàm đọc danh sách mẫu hatch (gán một lần).</summary>
        public static Func<IReadOnlyList<HatchPattern>>? Provider { get; set; }

        /// <summary>Đọc trên luồng giao diện.</summary>
        public static IReadOnlyList<HatchPattern> Patterns
        {
            get
            {
                if (_patterns is null)
                {
                    try
                    {
                        _patterns = Provider?.Invoke() ?? Array.Empty<HatchPattern>();
                    }
                    catch (Exception)
                    {
                        // Không đọc được file .pat: bảng chọn vẫn mở được, chỉ trống ảnh.
                        _patterns = Array.Empty<HatchPattern>();
                    }
                }

                return _patterns;
            }
        }

        /// <summary>Đã vẽ xong ảnh của mẫu này chưa (không vẽ thêm).</summary>
        public static bool IsReady(string name) => Images.ContainsKey(name);

        /// <summary>
        /// Vẽ trước ảnh mọi mẫu ở luồng nền. Gọi từ luồng giao diện; gọi nhiều lần chỉ chạy một lần.
        /// </summary>
        public static Task WarmUpAsync()
        {
            if (_warmUp != null)
            {
                return _warmUp;
            }

            IReadOnlyList<HatchPattern> patterns = Patterns; // đọc file .pat trên luồng giao diện
            _warmUp = Task.Run(() =>
            {
                foreach (HatchPattern pattern in patterns)
                {
                    Images.GetOrAdd(pattern.Name, _ => SafeRender(pattern));
                }
            });
            return _warmUp;
        }

        /// <summary>Định nghĩa mẫu theo tên (đọc trên luồng giao diện); null nếu tên rỗng / không có trong file .pat.</summary>
        public static HatchPattern? Find(string? name) => string.IsNullOrWhiteSpace(name)
            ? null
            : Patterns.FirstOrDefault(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase));

        /// <summary>Ảnh xem trước theo tên mẫu; null nếu tên rỗng / không có trong danh sách.</summary>
        public static ImageSource? Get(string? name)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                return null;
            }

            return Images.GetOrAdd(name!, key =>
            {
                HatchPattern? pattern = Patterns.FirstOrDefault(p => string.Equals(p.Name, key, StringComparison.OrdinalIgnoreCase));
                return pattern is null ? null : SafeRender(pattern);
            });
        }

        /// <summary>Ảnh dạng brush (phủ kín đúng khung, không tràn) — dùng cho ô nhỏ trong bảng.</summary>
        public static Brush? GetBrush(string? name)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                return null;
            }

            return BrushCache.GetOrAdd(name!, key =>
            {
                ImageSource? image = Get(key);
                if (image is null)
                {
                    return null;
                }

                var brush = new ImageBrush(image) { Stretch = Stretch.UniformToFill, AlignmentX = AlignmentX.Left, AlignmentY = AlignmentY.Top };
                brush.Freeze();
                return brush;
            });
        }

        private static ImageSource? SafeRender(HatchPattern pattern)
        {
            try
            {
                return HatchPreviewRenderer.Render(pattern);
            }
            catch (Exception)
            {
                return null; // mẫu lỗi: chỉ không có ảnh
            }
        }
    }
}
