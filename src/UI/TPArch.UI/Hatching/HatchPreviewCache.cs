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
                if (_patterns != null)
                {
                    return _patterns;
                }

                try
                {
                    IReadOnlyList<HatchPattern> read = Provider?.Invoke() ?? Array.Empty<HatchPattern>();
                    if (read.Count > 0)
                    {
                        _patterns = read; // chỉ nhớ khi đọc được — rỗng thì lần sau đọc lại (lỗi 28/10)
                    }

                    return read;
                }
                catch (Exception)
                {
                    // Không đọc được file .pat: bảng chọn vẫn mở được, chỉ trống ảnh.
                    return Array.Empty<HatchPattern>();
                }
            }
        }

        /// <summary>Quên danh sách + ảnh đã vẽ (sau khi thêm thư viện hatch) — lần sau đọc lại từ Provider.</summary>
        public static void Reset()
        {
            _patterns = null;
            _warmUp = null;
            Images.Clear();
            BrushCache.Clear();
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
            if (patterns.Count == 0)
            {
                return Task.CompletedTask; // chưa đọc được — lần sau thử lại
            }

            _warmUp = Task.Run(() =>
            {
                foreach (HatchPattern pattern in patterns)
                {
                    Images.GetOrAdd(pattern.Name, _ => SafeRender(pattern));
                }
            });
            return _warmUp;
        }

        /// <summary>
        /// Định nghĩa mẫu theo tên (đọc trên luồng giao diện): file .pat của AutoCAD, chưa đọc được thì mẫu dự phòng thông dụng
        /// (<see cref="BuiltInHatchPatterns"/>); null nếu tên rỗng / không biết mẫu.
        /// </summary>
        public static HatchPattern? Find(string? name)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                return null;
            }

            string key = name!.Trim();
            return Patterns.FirstOrDefault(p => string.Equals(p.Name, key, StringComparison.OrdinalIgnoreCase))
                ?? BuiltInHatchPatterns.Find(key);
        }

        /// <summary>Đã đọc được danh sách mẫu từ file .pat chưa.</summary>
        public static bool IsLoaded => _patterns != null;

        /// <summary>Ảnh xem trước theo tên mẫu; null nếu tên rỗng / không có trong danh sách.</summary>
        public static ImageSource? Get(string? name)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                return null;
            }

            if (Images.TryGetValue(name!, out ImageSource? cached))
            {
                return cached;
            }

            HatchPattern? pattern = Find(name);
            if (pattern is null)
            {
                return null; // chưa biết mẫu — không nhớ, đọc được file .pat thì có ảnh
            }

            return Images.GetOrAdd(name!, _ => SafeRender(pattern));
        }

        /// <summary>Ảnh dạng brush (phủ kín đúng khung, không tràn) — dùng cho ô nhỏ trong bảng.</summary>
        public static Brush? GetBrush(string? name)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                return null;
            }

            if (Get(name) is null)
            {
                return null; // không nhớ "không có" — lần sau thử lại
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

        /// <summary>
        /// Ảnh dạng brush vẽ bằng màu nét riêng (ô vật liệu ⚙ Tiêu chuẩn — người dùng chốt 18/12: mặc định theo màu layer, chỉnh màu thì theo màu đó).
        /// null màu = như <see cref="GetBrush(string?)"/>. Nhớ theo tên + màu (ít màu, vài chục mẫu → nhẹ).
        /// </summary>
        public static Brush? GetBrush(string? name, Color? ink)
        {
            if (ink is null)
            {
                return GetBrush(name);
            }

            if (string.IsNullOrWhiteSpace(name))
            {
                return null;
            }

            HatchPattern? pattern = Find(name);
            if (pattern is null)
            {
                return null;
            }

            Color color = ink.Value;
            string key = name!.Trim() + "|" + color.R + "," + color.G + "," + color.B;
            return BrushCache.GetOrAdd(key, _ =>
            {
                ImageSource? image = SafeRender(pattern, color);
                if (image is null)
                {
                    return null;
                }

                var brush = new ImageBrush(image) { Stretch = Stretch.UniformToFill, AlignmentX = AlignmentX.Left, AlignmentY = AlignmentY.Top };
                brush.Freeze();
                return brush;
            });
        }

        private static ImageSource? SafeRender(HatchPattern pattern, Color? ink = null)
        {
            try
            {
                return HatchPreviewRenderer.Render(pattern, ink);
            }
            catch (Exception)
            {
                return null; // mẫu lỗi: chỉ không có ảnh
            }
        }
    }
}
