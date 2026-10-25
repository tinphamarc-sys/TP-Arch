using System;
using System.Collections.Generic;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Cad.AutoCAD.Interop;

namespace TPArch.Module.Walls.Services
{
    /// <summary>
    /// Người dùng sửa block cửa / tường bằng lệnh AutoCAD thường → lúc rảnh, nếu trong số đối tượng vừa sửa có block cửa / tường lệch dữ liệu
    /// (<see cref="OpeningRefScanner.NeedsSync"/>) thì gửi <c>TPA_OPENING_SYNC_AUTO</c> — lệnh chỉ đồng bộ đúng các đối tượng đó
    /// (<see cref="TakeScope"/>). ADR-0011 I3 / I4. Cơ chế theo dõi dùng chung: <see cref="EditSync"/>.
    /// </summary>
    internal sealed class OpeningSyncWatcher : IDisposable
    {
        private bool _disposed;

        public OpeningSyncWatcher()
        {
            EditSync.Register(WallCommandNames.OpeningSyncAuto, (tr, db, scope) => OpeningRefScanner.NeedsSync(tr, db, scope),
                (message, ex) => WallsRuntime.Logger?.Error(message, ex));
        }

        /// <summary>Lấy (và xóa) phạm vi bộ theo dõi đã gửi cho <paramref name="db"/>; null = không còn gì (lệnh gửi trùng → bỏ qua).</summary>
        public static HashSet<long>? TakeScope(Database db) => EditSync.TakeScope(db, WallCommandNames.OpeningSyncAuto);

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            EditSync.Unregister(WallCommandNames.OpeningSyncAuto);
        }
    }
}
