using System;
using System.Collections.Generic;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Core.Geometry;

namespace TPArch.Cad.AutoCAD.Interop
{
    /// <summary>Tiết diện một cột trong toạ độ bản vẽ (đa giác lồi) + tầng — tường cùng tầng dừng ở mặt cột (07/11).</summary>
    public sealed class ColumnCutter
    {
        public ColumnCutter(string levelId, IReadOnlyList<Vector2> outline)
        {
            LevelId = levelId ?? string.Empty;
            Outline = outline ?? throw new ArgumentNullException(nameof(outline));
        }

        public string LevelId { get; }

        public IReadOnlyList<Vector2> Outline { get; }
    }

    /// <summary>Nguồn tiết diện cột (module Cấu kiện cài, đăng ký ở <c>Initialize</c>).</summary>
    public interface IColumnCutterSource
    {
        /// <summary>Mọi cột trong không gian <paramref name="spaceId"/> (đọc trong transaction đang mở).</summary>
        IReadOnlyList<ColumnCutter> Read(Transaction tr, Database db, ObjectId spaceId);
    }

    /// <summary>Vẽ lại tường chạm vùng cho trước (module Tường cài) — gọi sau khi cột được đặt / dời / sửa / xóa, CÙNG transaction → một bước UNDO.</summary>
    public interface IWallRefresher
    {
        /// <summary>Vẽ lại mọi tường trong <paramref name="spaceId"/> có khung bao chạm một trong <paramref name="areas"/>. Trả về số tường đã vẽ lại.</summary>
        int Refresh(Transaction tr, Database db, ObjectId spaceId, IReadOnlyList<IReadOnlyList<Vector2>> areas, ICollection<string> warnings);
    }

    /// <summary>
    /// Sổ đăng ký "tường dừng ở mặt cột" (người dùng chốt 07/11) — hai module không tham chiếu nhau: Cấu kiện cài <see cref="IColumnCutterSource"/>, Tường cài
    /// <see cref="IWallRefresher"/>. Logic cắt ở Core <c>WallColumnCut</c>. Tĩnh — module nạp trong cùng tiến trình AutoCAD (như <c>GridFollowers</c>).
    /// </summary>
    public static class WallCutters
    {
        private static readonly object Gate = new object();
        private static IColumnCutterSource? _source;
        private static IWallRefresher? _refresher;

        public static void Register(IColumnCutterSource source)
        {
            lock (Gate)
            {
                _source = source ?? throw new ArgumentNullException(nameof(source));
            }
        }

        public static void Register(IWallRefresher refresher)
        {
            lock (Gate)
            {
                _refresher = refresher ?? throw new ArgumentNullException(nameof(refresher));
            }
        }

        /// <summary>Cột trong không gian <paramref name="spaceId"/>; chưa có module Cấu kiện → rỗng.</summary>
        public static IReadOnlyList<ColumnCutter> Columns(Transaction tr, Database db, ObjectId spaceId)
        {
            IColumnCutterSource? source;
            lock (Gate)
            {
                source = _source;
            }

            return source is null || spaceId.IsNull ? Array.Empty<ColumnCutter>() : source.Read(tr, db, spaceId);
        }

        /// <summary>Vẽ lại tường chạm <paramref name="areas"/>; chưa có module Tường / không có vùng → 0.</summary>
        public static int Refresh(Transaction tr, Database db, ObjectId spaceId, IReadOnlyList<IReadOnlyList<Vector2>> areas, ICollection<string> warnings)
        {
            IWallRefresher? refresher;
            lock (Gate)
            {
                refresher = _refresher;
            }

            return refresher is null || spaceId.IsNull || areas is null || areas.Count == 0 ? 0 : refresher.Refresh(tr, db, spaceId, areas, warnings);
        }
    }
}
