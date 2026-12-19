using System.Runtime.CompilerServices;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Core.Settings;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Module.Settings.Services
{
    /// <summary>
    /// Số lẻ đơn vị dài theo tool (người dùng chốt 19/12, spec settings/drawing-units.md): nút gạt "Số lẻ" bật → bản vẽ mở / tạo mới đặt LUPREC theo bộ chuẩn, MỘT lần mỗi
    /// bản vẽ (người dùng đổi UNITS sau đó thì giữ — mục 29); Lưu / Áp chuẩn đặt ngay cho bản vẽ đang mở (<see cref="ApplyNow"/>, trong lệnh).
    /// Sự kiện mở / đổi bản vẽ chỉ hẹn việc lúc rảnh (mục 33); lúc rảnh mới đọc bộ chuẩn và đặt biến.
    /// </summary>
    public static class UnitsFollower
    {
        private static readonly ConditionalWeakTable<Database, object> Done = new ConditionalWeakTable<Database, object>();
        private static bool _started;
        private static bool _idleHooked;

        public static void Start()
        {
            if (_started)
            {
                return;
            }

            _started = true;
            AcApp.DocumentManager.DocumentCreated += OnDocumentChanged;
            AcApp.DocumentManager.DocumentBecameCurrent += OnDocumentChanged;
            Schedule(); // bản vẽ đã mở trước khi module nạp
        }

        public static void Stop()
        {
            if (!_started)
            {
                return;
            }

            _started = false;
            AcApp.DocumentManager.DocumentCreated -= OnDocumentChanged;
            AcApp.DocumentManager.DocumentBecameCurrent -= OnDocumentChanged;
            if (_idleHooked)
            {
                AcApp.Idle -= OnIdle;
                _idleHooked = false;
            }
        }

        /// <summary>Trong lệnh (Lưu / Áp chuẩn): đặt LUPREC bản vẽ đang mở theo <paramref name="settings"/> nếu nút gạt bật. Trả về true khi có đổi.</summary>
        public static bool ApplyNow(Document doc, ProjectSettings settings)
        {
            if (settings.Units?.Follow != true)
            {
                return false;
            }

            MarkDone(doc.Database);
            int? set = UnitRules.PrecisionToApply(settings.Units, doc.Database.Luprec);
            if (set is null)
            {
                return false;
            }

            doc.Database.Luprec = set.Value;
            return true;
        }

        private static void OnDocumentChanged(object? sender, DocumentCollectionEventArgs e) => Schedule();

        private static void Schedule()
        {
            if (_idleHooked)
            {
                return;
            }

            _idleHooked = true;
            AcApp.Idle += OnIdle;
        }

        private static void OnIdle(object? sender, System.EventArgs e)
        {
            Document? doc = AcApp.DocumentManager.MdiActiveDocument;
            if (doc is null || Done.TryGetValue(doc.Database, out _))
            {
                Unhook();
                return;
            }

            if (!doc.Editor.IsQuiescent)
            {
                return; // đang có lệnh — chờ lần rảnh sau
            }

            Unhook();
            try
            {
                ProjectSettings? settings = SettingsRuntime.Service?.GetCurrent();
                if (settings?.Units?.Follow != true)
                {
                    return; // tắt: không đánh dấu — bật lên sau thì bản vẽ chưa theo sẽ theo khi chuyển tới
                }

                MarkDone(doc.Database);
                int? set = UnitRules.PrecisionToApply(settings.Units, doc.Database.Luprec);
                if (set is null)
                {
                    return;
                }

                // Ghi ngoài lệnh phải khóa (mục 20: chỉ khi thật cần — một lần mỗi bản vẽ, chỉ khi số khác).
                using (doc.LockDocument())
                {
                    doc.Database.Luprec = set.Value;
                }
            }
            catch (System.Exception ex)
            {
                SettingsRuntime.Logger?.Warn("Không đặt được số lẻ đơn vị (LUPREC): " + ex.Message);
            }
        }

        private static void Unhook()
        {
            if (_idleHooked)
            {
                AcApp.Idle -= OnIdle;
                _idleHooked = false;
            }
        }

        private static void MarkDone(Database db)
        {
            if (!Done.TryGetValue(db, out _))
            {
                Done.Add(db, new object());
            }
        }
    }
}
