using System;
using System.Collections.Generic;
using System.IO;
using Autodesk.AutoCAD.ApplicationServices;
using TPArch.Cad.AutoCAD;
using TPArch.Core.Abstractions;
using TPArch.Core.Persistence;
using TPArch.Core.Settings;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Standards
{
    /// <summary>
    /// Bộ tiêu chuẩn CHUNG trong thư mục TP Arch (spec settings/tp-arch-folder.md câu 4, ADR-0031): mọi bản vẽ đọc cùng một bộ — <c>Tiêu chuẩn\&lt;tên&gt;.json</c>,
    /// tên bộ đang dùng ghi trong <c>tparch.json</c>; chưa có bộ nào → tiêu chuẩn gốc của tool. KHÔNG đọc <c>TPA_SETTINGS</c> trong bản vẽ nữa (câu 5).
    /// Bộ nhớ đệm trong phiên; file đổi bên ngoài (máy khác qua Google Drive) → đọc lại khi ngày sửa file đổi (kiểm tối đa 2 giây / lần — mục 33).
    /// Ghi bộ chỉ ở lệnh (TPA_SETTINGS_SAVE / _LOAD, bảng Loại cửa / Ký hiệu tag) và thao tác file thuần của danh sách bộ (đổi tên / xóa).
    /// </summary>
    public sealed class SettingsService : ISettingsService, IStandardsSets, IDisposable
    {
        private static readonly TimeSpan CheckEvery = TimeSpan.FromSeconds(2);

        private readonly ProjectSettings _defaults;
        private readonly ITpaLogger _logger;
        private readonly object _gate = new object();
        private bool _subscribed;

        private ProjectSettings? _cached;
        private string? _cachedName;
        private string? _cachedFile;
        private DateTime _cachedWrite;
        private DateTime _infoWrite;
        private string? _cachedStamp;
        private DateTime _lastCheck = DateTime.MinValue;
        private string? _readError;

        public SettingsService(ProjectSettings defaults, ITpaLogger logger)
        {
            _defaults = defaults ?? throw new ArgumentNullException(nameof(defaults));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
            TpaFolder.Changed += OnFolderChanged;
        }

        public event EventHandler? Changed;

        /// <summary>Bản nháp từ tab Tiêu chuẩn chờ lệnh TPA_SETTINGS_SAVE ghi.</summary>
        public ProjectSettings? Pending { get; set; }

        /// <summary>Tên bộ mới chờ lệnh TPA_SETTINGS_SAVE (ô "Lưu thành bộ mới"); null = ghi đè bộ đang dùng.</summary>
        public string? PendingSaveAs { get; set; }

        /// <summary>Bộ chờ lệnh TPA_SETTINGS_LOAD dùng (bấm một bộ trong danh sách 📂).</summary>
        public string? PendingLoad { get; set; }

        /// <summary>Lệnh TPA_SETTINGS_SAVE áp luôn bộ vừa ghi lên bản vẽ đang mở ("Lưu và áp" của nút Áp chuẩn).</summary>
        public bool ApplyAfterSave { get; set; }

        public bool DocumentSwitch { get; private set; }

        /// <summary>Thư mục các bộ: <c>TP Arch\Tiêu chuẩn</c>.</summary>
        public string Folder => TpaFolder.StandardsFolder;

        /// <summary>Đã có bộ tiêu chuẩn lưu trong thư mục TP Arch (false = đang dùng tiêu chuẩn gốc của tool).</summary>
        public bool CurrentDrawingHasSettings => ActiveName != null;

        /// <summary>Tên bộ đang dùng; null = chưa có bộ nào (tiêu chuẩn gốc).</summary>
        public string? ActiveName
        {
            get
            {
                lock (_gate)
                {
                    Refresh(false);
                    return _cachedName;
                }
            }
        }

        /// <summary>Lỗi đọc bộ đang dùng lần gần nhất (file hỏng / bản tool mới hơn) — tab báo; rỗng = không lỗi.</summary>
        public string ReadError
        {
            get
            {
                lock (_gate)
                {
                    Refresh(false);
                    return _readError ?? string.Empty;
                }
            }
        }

        /// <summary>Dấu bộ đang dùng (tên + dấu nội dung) — so với dấu ghi trong bản vẽ để biết bản vẽ đã theo bộ mới chưa; null = chưa có bộ (không đồng bộ).</summary>
        public string? CurrentStamp
        {
            get
            {
                lock (_gate)
                {
                    Refresh(false);
                    return _cachedStamp;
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
            lock (_gate)
            {
                Refresh(false);
                return SettingsStorage.Clone(_cached ?? _defaults);
            }
        }

        /// <summary>Các bộ trong thư mục (theo tên).</summary>
        public IReadOnlyList<string> SetNames() => StandardsLibrary.Names(Folder);

        /// <summary>
        /// Ghi <paramref name="settings"/>: <paramref name="saveAs"/> rỗng → ghi đè bộ đang dùng (chưa có → tạo "Tiêu chuẩn chung"); có tên → bộ mới (trùng tên → "Tên (2)") và dùng nó.
        /// Trả về tên bộ đã ghi. Lỗi đĩa ném ra (lệnh báo).
        /// </summary>
        public string Save(ProjectSettings settings, string? saveAs)
        {
            lock (_gate)
            {
                Refresh(true);
                string folder = Folder;
                string name = string.IsNullOrWhiteSpace(saveAs)
                    ? _cachedName ?? StandardsSets.DefaultName
                    : StandardsLibrary.UniqueName(folder, saveAs);
                name = StandardsLibrary.Write(folder, name, settings);
                RecordActive(name);
                Refresh(true);
                return name;
            }
        }

        public string SaveShared(ProjectSettings settings) => Save(settings, null);

        /// <summary>Dùng bộ <paramref name="name"/> (ghi vào tparch.json). Không có bộ đó → <see cref="ArgumentException"/>; file hỏng → <see cref="InvalidDataException"/>.</summary>
        public ProjectSettings Use(string name)
        {
            lock (_gate)
            {
                ProjectSettings settings = StandardsLibrary.Read(Folder, name)
                    ?? throw new ArgumentException("Không còn bộ \"" + name + "\".", nameof(name));
                RecordActive(name);
                Refresh(true);
                return SettingsStorage.Clone(settings);
            }
        }

        /// <summary>Đổi tên bộ (bộ đang dùng → tparch.json theo tên mới). Trả về tên mới.</summary>
        public string Rename(string oldName, string newName)
        {
            lock (_gate)
            {
                Refresh(true);
                bool active = _cachedName != null && TpaFolderLayout.SameName(_cachedName, oldName);
                string renamed = StandardsLibrary.Rename(Folder, oldName, newName);
                if (active)
                {
                    RecordActive(renamed);
                }

                Refresh(true);
                return renamed;
            }
        }

        /// <summary>Xóa bộ (vào Thùng rác Windows). Bộ đang dùng không xóa được → <see cref="InvalidOperationException"/>.</summary>
        public void Delete(string name)
        {
            lock (_gate)
            {
                Refresh(true);
                if (_cachedName != null && TpaFolderLayout.SameName(_cachedName, name))
                {
                    throw new InvalidOperationException("Bộ đang dùng — chọn bộ khác trước khi xóa.");
                }

                string? file = StandardsLibrary.FileOf(Folder, name);
                if (file != null)
                {
                    RecycleBin.Delete(file);
                }

                Refresh(true);
            }
        }

        /// <summary>Báo cho giao diện nạp lại (sau khi lệnh lưu / nạp chạy xong).</summary>
        public void RaiseChanged() => Changed?.Invoke(this, EventArgs.Empty);

        public void Dispose()
        {
            TpaFolder.Changed -= OnFolderChanged;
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

        private void RecordActive(string name)
        {
            TpaFolderInfo info = TpaFolder.ReadInfo();
            info.Standards = name;
            if (!TpaFolder.WriteInfo(info))
            {
                _logger.Warn("Không ghi được tparch.json (bộ tiêu chuẩn đang dùng).");
            }
        }

        /// <summary>Đọc lại bộ đang dùng khi tên / file / ngày sửa đổi. <paramref name="force"/> = bỏ qua nhịp 2 giây.</summary>
        private void Refresh(bool force)
        {
            DateTime now = DateTime.UtcNow;
            if (!force && _lastCheck != DateTime.MinValue && now - _lastCheck < CheckEvery)
            {
                return;
            }

            _lastCheck = now;
            try
            {
                // Nhịp thường: chỉ xem ngày sửa của tparch.json + file bộ đang dùng (2 lần đọc thông tin file) — không duyệt thư mục (mục 33, ổ mạng / Google Drive).
                DateTime info = WriteTime(TpaFolder.MarkerPath);
                if (!force && _cachedFile != null && info == _infoWrite)
                {
                    DateTime current = WriteTime(_cachedFile);
                    if (current != DateTime.MinValue && current == _cachedWrite)
                    {
                        return;
                    }
                }

                string folder = Folder;
                string? name = StandardsLibrary.ActiveName(folder, TpaFolder.ReadInfo().Standards);
                string? file = name is null ? null : StandardsLibrary.FileOf(folder, name);
                DateTime write = WriteTime(file);
                if (!force && string.Equals(name, _cachedName, StringComparison.Ordinal)
                    && string.Equals(file, _cachedFile, StringComparison.OrdinalIgnoreCase) && write == _cachedWrite)
                {
                    _infoWrite = info;
                    return;
                }

                ProjectSettings? settings = null;
                string? error = null;
                if (name != null)
                {
                    try
                    {
                        settings = StandardsLibrary.Read(folder, name);
                    }
                    catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                    {
                        // Tạm thời (file đang khóa lúc Google Drive đồng bộ…): GIỮ bộ đang dùng, nhịp sau đọc lại — không lặng lẽ về tiêu chuẩn gốc.
                        _logger.Warn("Chưa đọc được bộ tiêu chuẩn, thử lại sau: " + ex.Message);
                        return;
                    }
                    catch (Exception ex)
                    {
                        error = "Bộ \"" + name + "\" không đọc được — đang dùng tiêu chuẩn gốc: " + ex.Message;
                        _logger.Warn("Bộ tiêu chuẩn hỏng, dùng tiêu chuẩn gốc: " + ex.Message);
                    }
                }

                _infoWrite = info;
                _cachedName = name;
                _cachedFile = file;
                _cachedWrite = write;
                _cached = settings;
                _cachedStamp = settings is null ? null : name + "|" + StandardsSets.Stamp(settings);
                _readError = error;
            }
            catch (Exception ex)
            {
                // Thư mục không mở được / đường dẫn hỏng: giữ những gì đang có (lần đầu = tiêu chuẩn gốc), không làm hỏng lệnh đang gọi.
                _logger.Warn("Không đọc được thư mục tiêu chuẩn: " + ex.Message);
            }
        }

        private static DateTime WriteTime(string? path)
        {
            try
            {
                return path != null && File.Exists(path) ? File.GetLastWriteTimeUtc(path) : DateTime.MinValue;
            }
            catch (Exception)
            {
                return DateTime.MinValue;
            }
        }

        private void OnFolderChanged()
        {
            lock (_gate)
            {
                _lastCheck = DateTime.MinValue;
                _cachedName = null;
                _cachedFile = null;
                _cached = null;
                _cachedStamp = null;
                Refresh(true);
            }

            Pending = null;
            RaiseChanged();
        }

        /// <summary>Chuyển bản vẽ: tiêu chuẩn không đổi (bộ chung) nhưng module khác còn nạp lại dữ liệu theo bản vẽ qua <see cref="Changed"/>; bản nháp tab giữ nguyên.</summary>
        private void OnDocumentActivated(object sender, DocumentCollectionEventArgs e)
        {
            DocumentSwitch = true;
            try
            {
                RaiseChanged();
            }
            finally
            {
                DocumentSwitch = false;
            }
        }
    }
}
