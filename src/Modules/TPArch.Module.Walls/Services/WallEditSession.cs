using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;
using TPArch.Core.Walls;
using TPArch.UI.State;

namespace TPArch.Module.Walls.Services
{
    /// <summary>
    /// Trạng thái dùng chung giữa tab Shop Tường và các lệnh tường (spec wall-edit.md). KHÔNG dùng AutoCAD API:
    /// tường đang sửa lưu bằng handle (số), lệnh tự đổi handle → ObjectId.
    /// </summary>
    public sealed class WallEditSession
    {
        private IReadOnlyList<long> _handles = Array.Empty<long>();

        /// <summary>Tab Shop Tường gán hàm này để lệnh lấy thông số đang hiện trên tab.</summary>
        public Func<WallTemplate>? TemplateProvider { get; set; }

        /// <summary>Có tường đang chờ "Cập nhật tường (lưu)".</summary>
        public bool IsEditing => _handles.Count > 0;

        public int EditingCount => _handles.Count;

        public IReadOnlyList<long> EditingHandles => _handles;

        /// <summary>Thông số của tường đầu tiên lúc bấm "Chọn tường Sửa" — để biết người dùng đã đổi những gì.</summary>
        public WallTemplate? LoadedTemplate { get; private set; }

        /// <summary>Bản vẽ chứa các tường đang sửa (đối tượng Document, để kiểu object cho lớp này không phụ thuộc AutoCAD).</summary>
        public object? Owner { get; private set; }

        /// <summary>Bắt đầu sửa: tab nạp <see cref="LoadedTemplate"/> lên giao diện.</summary>
        public event EventHandler? EditStarted;

        /// <summary>Bắt đầu / kết thúc sửa.</summary>
        public event EventHandler? StateChanged;

        /// <summary>Đang sửa vì người dùng bấm chọn tường khi không có lệnh (ESC / bỏ chọn → thoát, tab trở lại như trước).</summary>
        public bool FromSelection { get; private set; }

        public void BeginEdit(object owner, IEnumerable<long> handles, WallTemplate loaded, bool fromSelection = false)
        {
            Owner = owner ?? throw new ArgumentNullException(nameof(owner));
            FromSelection = fromSelection;
            _handles = (handles ?? throw new ArgumentNullException(nameof(handles))).Distinct().ToList();
            LoadedTemplate = (loaded ?? throw new ArgumentNullException(nameof(loaded))).Clone();
            EditStarted?.Invoke(this, EventArgs.Empty);
            StateChanged?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>Tường block cũ vừa chuyển sang nét tim (ADR-0021 — handle mới): giữ phiên sửa trỏ đúng tường.</summary>
        public void ReplaceHandle(long old, long fresh)
        {
            if (old != fresh && _handles.Contains(old))
            {
                _handles = _handles.Select(h => h == old ? fresh : h).Distinct().ToList();
            }

            if (old != fresh && !OpeningFree && OpeningWallHandle == old)
            {
                OpeningWallHandle = fresh; // cửa đang sửa nằm trên tường vừa đổi handle (mini panel cửa nạp lại đúng tường — 11/12)
            }
        }

        // ------------------------------------------------------------------ Cửa (spec opening.md)

        /// <summary>Tab gán: thông số cửa đang hiện ở nhóm 4.</summary>
        public Func<OpeningTemplate>? OpeningTemplateProvider { get; set; }

        /// <summary>Chế độ đặt cửa trên tab (OpeningPlacement.Center / Start / End).</summary>
        public Func<string>? PlacementProvider { get; set; }

        public bool IsEditingOpening => OpeningWallHandle != 0 && OpeningId != null;

        /// <summary>Tường chứa cửa đang sửa; cửa tự do (<see cref="OpeningFree"/>) → handle chính block cửa tự do.</summary>
        public long OpeningWallHandle { get; private set; }

        /// <summary>Cửa đang sửa là CỬA TỰ DO (10/12 — block cửa đứng riêng, không thuộc tường).</summary>
        public bool OpeningFree { get; private set; }

        public string? OpeningId { get; private set; }

        public object? OpeningOwner { get; private set; }

        /// <summary>Thông số cửa đang sửa (để tab nạp lên).</summary>
        public OpeningTemplate? LoadedOpening { get; private set; }

        /// <summary>Mô tả cửa đang sửa, vd. "Cửa đi 900×2200".</summary>
        public string OpeningCaption { get; private set; } = string.Empty;

        /// <summary>
        /// Cửa đang sửa nằm TRONG block (block tầng đã đóng, block đối tác, hình triển khai trỏ về cửa trong block — 14/12 "lấy cửa từ bất cứ chỗ nào"): không chọn thẳng được block cửa
        /// → mini panel giữ theo vùng chọn lúc mở (<see cref="OpeningPin"/>); sửa vẫn ghi thẳng mô hình trong block.
        /// </summary>
        public bool OpeningNested => OpeningPin != null;

        /// <summary>Handle các đối tượng đang chọn lúc mở panel cửa trong block (bản chèn block / nét hình triển khai); null = cửa chọn thẳng.</summary>
        public long[]? OpeningPin { get; private set; }

        /// <summary>Cửa vừa mở (<see cref="BeginOpeningEdit"/>) nằm trong block: giữ panel khi vùng chọn vẫn là <paramref name="selection"/>.</summary>
        public void PinOpening(long[] selection) => OpeningPin = selection ?? Array.Empty<long>();

        private const string LastOpeningKey = "doors.last";

        /// <summary>Thông số chọn lần cuối ở bảng "Thông tin cửa" (để lần sau mở bảng thấy lại) — nhớ trên máy (nguyên tắc 22).</summary>
        public OpeningTemplate? LastOpening { get; private set; } = SavedOpening.Load(ToolState.GetObject<SavedOpening>(LastOpeningKey));

        /// <summary>Người dùng vừa bấm OK ở bảng "Thông tin cửa" → tab cập nhật nhóm 4 theo.</summary>
        public event EventHandler? OpeningTemplatePublished;

        public void PublishOpeningTemplate(OpeningTemplate template)
        {
            LastOpening = (template ?? throw new ArgumentNullException(nameof(template))).Clone();
            ToolState.SetObject(LastOpeningKey, SavedOpening.From(LastOpening));
            OpeningTemplatePublished?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>Bắt đầu sửa cửa: tab nạp <see cref="LoadedOpening"/>.</summary>
        public event EventHandler? OpeningEditStarted;

        public void BeginOpeningEdit(object owner, long wallHandle, string openingId, OpeningTemplate loaded, string caption, bool free = false)
        {
            OpeningOwner = owner ?? throw new ArgumentNullException(nameof(owner));
            OpeningWallHandle = wallHandle;
            OpeningFree = free;
            OpeningId = openingId ?? throw new ArgumentNullException(nameof(openingId));
            LoadedOpening = (loaded ?? throw new ArgumentNullException(nameof(loaded))).Clone();
            OpeningCaption = caption ?? string.Empty;
            OpeningPin = null;
            OpeningEditStarted?.Invoke(this, EventArgs.Empty);
            StateChanged?.Invoke(this, EventArgs.Empty);
        }

        public void EndOpeningEdit()
        {
            if (!IsEditingOpening)
            {
                return;
            }

            OpeningOwner = null;
            OpeningWallHandle = 0;
            OpeningFree = false;
            OpeningId = null;
            LoadedOpening = null;
            OpeningCaption = string.Empty;
            OpeningPin = null;
            StateChanged?.Invoke(this, EventArgs.Empty);
        }

        public void EndEdit()
        {
            if (!IsEditing && Owner is null)
            {
                return;
            }

            _handles = Array.Empty<long>();
            LoadedTemplate = null;
            Owner = null;
            FromSelection = false;
            StateChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>Cửa lần trước lưu trên máy (không gồm số hiệu — mỗi cửa một số).</summary>
    [DataContract]
    internal sealed class SavedOpening
    {
        [DataMember(Name = "doorTypeId", Order = 1)]
        public string? DoorTypeId { get; set; }

        [DataMember(Name = "typeId", Order = 2)]
        public string? TypeId { get; set; }

        [DataMember(Name = "symbol", Order = 3)]
        public string? Symbol { get; set; }

        [DataMember(Name = "hingeLeft", Order = 4)]
        public bool HingeOnViewerLeft { get; set; }

        [DataMember(Name = "toward", Order = 5)]
        public bool OpenTowardCursor { get; set; }

        [DataMember(Name = "width", Order = 6)]
        public double Width { get; set; }

        [DataMember(Name = "height", Order = 7)]
        public double Height { get; set; }

        [DataMember(Name = "sill", Order = 8)]
        public double SillHeight { get; set; }

        [DataMember(Name = "style", Order = 9)]
        public OpeningStyle? Style { get; set; }

        public static SavedOpening From(OpeningTemplate t) => new SavedOpening
        {
            DoorTypeId = t.DoorTypeId,
            TypeId = t.TypeId,
            Symbol = t.Symbol,
            HingeOnViewerLeft = t.HingeOnViewerLeft,
            OpenTowardCursor = t.OpenTowardCursor,
            Width = t.Width,
            Height = t.Height,
            SillHeight = t.SillHeight,
            Style = t.Style.Clone(),
        };

        public static OpeningTemplate? Load(SavedOpening? saved)
        {
            if (saved is null || !(saved.Width > 0) || !(saved.Height > 0))
            {
                return null;
            }

            return new OpeningTemplate
            {
                DoorTypeId = saved.DoorTypeId ?? string.Empty,
                TypeId = saved.TypeId ?? string.Empty,
                Symbol = saved.Symbol ?? string.Empty,
                HingeOnViewerLeft = saved.HingeOnViewerLeft,
                OpenTowardCursor = saved.OpenTowardCursor,
                Width = saved.Width,
                Height = saved.Height,
                SillHeight = saved.SillHeight,
                Style = saved.Style?.Clone() ?? new OpeningStyle(),
            };
        }
    }
}
