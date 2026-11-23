using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Core.Persistence;
using TPArch.Core.Project;
using TPArch.Core.Settings;

namespace TPArch.Cad.AutoCAD
{
    /// <summary>
    /// Tỷ lệ chú thích theo TẦNG của đối tượng (B6c2 — người dùng chốt 17/11 "mỗi tầng tỷ lệ riêng"): hatch tường / cột, nét đứt dầm, chữ sàn, tag phòng vẽ theo tỷ lệ của tầng
    /// chứa đối tượng; tầng chưa đặt riêng → tỷ lệ ở Cài đặt. Đọc khung công trình TRONG giao dịch đang chạy (thấy cả tỷ lệ tầng vừa ghi trong cùng lệnh — không đọc qua
    /// <c>IProjectService</c>: đọc ngoài giao dịch đụng bản ghi đang mở ghi). Đọc một lần mỗi bộ vẽ (mỗi lệnh).
    /// </summary>
    public sealed class LevelAnnotationScale
    {
        private readonly Transaction _tr;
        private readonly Database _db;
        private ProjectModel? _project;
        private bool _read;

        public LevelAnnotationScale(Transaction tr, Database db)
        {
            _tr = tr ?? throw new ArgumentNullException(nameof(tr));
            _db = db ?? throw new ArgumentNullException(nameof(db));
        }

        /// <summary>Cài đặt để vẽ chú thích của đối tượng thuộc tầng <paramref name="levelId"/> (cùng tỷ lệ → chính <paramref name="settings"/>).</summary>
        public ProjectSettings Settings(ProjectSettings settings, string? levelId) => LevelScales.ForLevel(settings, Project(), levelId);

        /// <summary>Tỷ lệ chú thích của tầng (riêng của tầng → Cài đặt → 1:100).</summary>
        public double Scale(ProjectSettings settings, string? levelId) => LevelScales.Of(Project(), settings, levelId);

        private ProjectModel? Project()
        {
            if (!_read)
            {
                _read = true;
                _project = Read(_tr, _db);
            }

            return _project;
        }

        /// <summary>Khung công trình lưu trong bản vẽ (chưa có / hỏng → null: mọi tầng theo Cài đặt).</summary>
        public static ProjectModel? Read(Transaction tr, Database db)
        {
            try
            {
                DataEnvelope? envelope = EnvelopeStore.ReadNamed(tr, db, ProjectStorage.Key);
                return ProjectStorage.IsProject(envelope) ? ProjectStorage.Serializer.Unwrap(envelope!) : null;
            }
            catch (System.Exception)
            {
                return null; // khung hỏng / phiên bản lạ: mọi tầng theo Cài đặt — không làm hỏng lệnh vẽ (ProjectService báo lỗi khi đọc ở tab)
            }
        }
    }

    /// <summary>
    /// Bộ "theo tỷ lệ tầng" của MỘT module (B6c2): tỷ lệ một tầng vừa đổi (bảng nhỏ khung mặt bằng, sửa TY_LE trên tên bản vẽ) → vẽ lại đối tượng của tầng đó có chú thích
    /// theo tỷ lệ (hatch, chữ, nét đứt). Module vẽ đối tượng cài và đăng ký ở <c>Initialize</c>; module Công trình gọi TRONG giao dịch đổi tỷ lệ → một bước UNDO.
    /// </summary>
    public interface ILevelScaleFollower
    {
        /// <summary>
        /// Vẽ lại đối tượng của tầng <paramref name="levelId"/> theo dữ liệu đang có (không tính lại cao độ / biên). Đối tượng có sửa của đối tác chưa quét → bỏ qua, ghi
        /// vào <paramref name="warnings"/>. Trả số đối tượng đã vẽ lại.
        /// </summary>
        int Redraw(Transaction tr, Database db, ProjectSettings settings, string levelId, ICollection<string> warnings);
    }

    /// <summary>Danh bạ bộ theo tỷ lệ tầng (tĩnh — module nạp trong cùng tiến trình AutoCAD). Thứ tự gọi = thứ tự đăng ký.</summary>
    public static class LevelScaleFollowers
    {
        private static readonly List<ILevelScaleFollower> Registered = new List<ILevelScaleFollower>();

        public static void Register(ILevelScaleFollower follower)
        {
            if (follower is null)
            {
                throw new ArgumentNullException(nameof(follower));
            }

            lock (Registered)
            {
                Registered.RemoveAll(f => f.GetType() == follower.GetType());
                Registered.Add(follower);
            }
        }

        /// <summary>Gọi mọi bộ đã đăng ký cho tầng <paramref name="levelId"/> (trong giao dịch của lệnh). Trả tổng số đối tượng vẽ lại.</summary>
        public static int Redraw(Transaction tr, Database db, ProjectSettings settings, string levelId, ICollection<string> warnings)
        {
            if (string.IsNullOrEmpty(levelId))
            {
                return 0;
            }

            List<ILevelScaleFollower> all;
            lock (Registered)
            {
                all = Registered.ToList();
            }

            return all.Sum(f => f.Redraw(tr, db, settings, levelId, warnings));
        }
    }
}
