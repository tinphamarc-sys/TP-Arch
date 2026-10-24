using System;
using System.IO;
using Autodesk.AutoCAD.ApplicationServices;
using TPArch.Cad.AutoCAD;
using TPArch.Core.Abstractions;
using TPArch.Core.Settings;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Standards
{
    /// <summary>
    /// Cài đặt của bản vẽ đang mở. Đọc mỗi lần gọi (dữ liệu nhỏ) để luôn đúng sau UNDO / đổi bản vẽ.
    /// Ghi chỉ diễn ra trong lệnh TPA_SETTINGS_SAVE / TPA_SETTINGS_RESET (module Settings) — rule: nút chỉ gọi lệnh.
    /// </summary>
    public sealed class SettingsService : ISettingsService, IDisposable
    {
        private readonly ProjectSettings _defaults;
        private readonly ITpaLogger _logger;
        private bool _subscribed;

        public SettingsService(ProjectSettings defaults, ITpaLogger logger)
        {
            _defaults = defaults ?? throw new ArgumentNullException(nameof(defaults));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        public event EventHandler? Changed;

        /// <summary>Bản nháp từ tab Cài đặt chờ lệnh TPA_SETTINGS_SAVE ghi vào bản vẽ.</summary>
        public ProjectSettings? Pending { get; set; }

        public bool CurrentDrawingHasSettings
        {
            get
            {
                Document? doc = AcApp.DocumentManager.MdiActiveDocument;
                if (doc is null)
                {
                    return false;
                }

                try
                {
                    return doc.RunLocked(tr => DrawingSettingsStore.Exists(tr, doc.Database));
                }
                catch (System.Exception ex)
                {
                    _logger.Error("Không đọc được cài đặt trong bản vẽ.", ex);
                    return false;
                }
            }
        }

        /// <summary>Theo dõi việc chuyển bản vẽ để báo <see cref="Changed"/>. Gọi một lần lúc module khởi tạo.</summary>
        public void StartListening()
        {
            if (_subscribed)
            {
                return;
            }

            AcApp.DocumentManager.DocumentActivated += OnDocumentActivated;
            _subscribed = true;
        }

        public ProjectSettings GetDefaults() => SettingsStorage.Clone(_defaults);

        public ProjectSettings GetCurrent()
        {
            Document? doc = AcApp.DocumentManager.MdiActiveDocument;
            if (doc is null)
            {
                return GetDefaults();
            }

            try
            {
                ProjectSettings? stored = doc.RunLocked(tr => DrawingSettingsStore.Read(tr, doc.Database));
                return stored ?? GetDefaults();
            }
            catch (InvalidDataException ex)
            {
                // Vd. bản vẽ tạo bởi TP-Arch mới hơn: báo một lần trong log, dùng mặc định để vẫn làm việc được.
                _logger.Warn("Cài đặt trong bản vẽ không đọc được, dùng mặc định: " + ex.Message);
                return GetDefaults();
            }
        }

        /// <summary>Báo cho giao diện nạp lại (sau khi lệnh lưu / về mặc định chạy xong).</summary>
        public void RaiseChanged() => Changed?.Invoke(this, EventArgs.Empty);

        public void Dispose()
        {
            if (_subscribed)
            {
                try
                {
                    AcApp.DocumentManager.DocumentActivated -= OnDocumentActivated;
                }
                catch (System.Exception)
                {
                    // AutoCAD đang đóng: bỏ qua.
                }

                _subscribed = false;
            }
        }

        private void OnDocumentActivated(object sender, DocumentCollectionEventArgs e)
        {
            Pending = null;
            RaiseChanged();
        }
    }
}
