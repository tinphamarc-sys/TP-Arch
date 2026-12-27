using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Cad.AutoCAD;
using TPArch.Core.Abstractions;
using TPArch.Core.Geometry;
using TPArch.Core.Interior;
using TPArch.Core.Settings;
using TPArch.Core.Walls;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Module.Interior.Services
{
    /// <summary>
    /// Số đo ảo của MỘT món đồ đang chọn (spec furniture-free-place): 4 phía tới tường / đồ gần nhất, Tab hoặc bấm số → gõ → chỉ món đó dời (<see cref="InteriorCommandNames.FurnitureQuickEdit"/>).
    /// Món trên mặt cắt / mặt đứng: thêm số tới sàn, tới trần.
    /// Sự kiện chọn chỉ GHI NHỚ, tính lúc AutoCAD rảnh; cảnh quanh đồ đọc một lần, giữ tới khi có lệnh làm đổi bản vẽ (AGENTS mục 33). Hình + ô gõ dùng chung với tường (<see cref="ITempDimEditor"/>).
    /// </summary>
    internal sealed class FurnitureDimsHost : IDisposable
    {
        /// <summary>Lệnh chỉ đổi khung nhìn / vùng chọn: cảnh đã đọc còn đúng.</summary>
        private static readonly HashSet<string> ViewCommands = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "ZOOM", "PAN", "RTPAN", "RTZOOM", "REGEN", "REGENALL", "REDRAW", "SELECT", "QSELECT", "PROPERTIES", "3DORBIT", "VIEW", "PLAN", "OSNAP", "HELP",
        };

        private readonly ICommandSender _commands;
        private (Document Doc, long Handle)? _pending;
        private (Document Doc, ObjectId Space, FurnitureSurroundings Data)? _cache;
        private (Document Doc, ObjectId Space, FurnitureFaceScene Data)? _faces; // quanh món trên mặt cắt / mặt đứng
        private bool _waiting;
        private bool _shown;

        public FurnitureDimsHost(ICommandSender commands)
        {
            _commands = commands ?? throw new ArgumentNullException(nameof(commands));
        }

        /// <summary>Hiện số đo của món này khi AutoCAD rảnh.</summary>
        public void Request(Document doc, long handle)
        {
            _pending = (doc, handle);
            if (!_waiting)
            {
                _waiting = true;
                AcApp.Idle += OnIdle;
            }
        }

        public void Clear()
        {
            _pending = null;
            if (_shown)
            {
                _shown = false;
                InteriorRuntime.Host?.GetService<ITempDimEditor>()?.Clear();
            }
        }

        /// <summary>Một lệnh vừa xong / bị hủy: có thể đã đổi bản vẽ → lần sau đọc lại cảnh.</summary>
        public void CommandDone(string? command)
        {
            if (!ViewCommands.Contains((command ?? string.Empty).TrimStart('\'', '_', '.')))
            {
                _cache = null;
                _faces = null;
                FurnitureGripOverrule.Forget();
            }
        }

        /// <summary>Đổi bản vẽ.</summary>
        public void Reset()
        {
            _cache = null;
            _faces = null;
            FurnitureGripOverrule.Forget();
            FurnitureLibrary.ForgetPictures();
            Clear();
        }

        public void Dispose()
        {
            _pending = null;
            _cache = null;
            _faces = null;
            Stop();
        }

        private void Stop()
        {
            if (_waiting)
            {
                _waiting = false;
                AcApp.Idle -= OnIdle;
            }
        }

        private void OnIdle(object? sender, EventArgs e)
        {
            Stop();
            if (!(_pending is (Document doc, long handle)))
            {
                return;
            }

            _pending = null;
            try
            {
                if (ReferenceEquals(doc, AcApp.DocumentManager.MdiActiveDocument) && string.IsNullOrEmpty(doc.CommandInProgress))
                {
                    Show(doc, handle);
                }
            }
            catch (System.Exception ex)
            {
                InteriorRuntime.Logger?.Error("Không hiện được số đo ảo của đồ nội thất.", ex);
            }
        }

        private void Show(Document doc, long handle)
        {
            ITempDimEditor? editor = InteriorRuntime.Host?.GetService<ITempDimEditor>();
            if (editor is null)
            {
                return; // module Tường chưa nạp
            }

            Database db = doc.Database;
            string levelId = InteriorRuntime.CurrentLevel().Id;
            List<(TempDim Dim, Vector2 Direction)> dims;
            double height;
            double? elevation = null;
            using (Transaction tr = doc.TransactionManager.StartOpenCloseTransaction()) // chỉ đọc, không khóa bản vẽ (AGENTS mục 20)
            {
                if (!db.TryGetObjectId(new Handle(handle), out ObjectId id) || id.IsErased || !(tr.GetObject(id, OpenMode.ForRead) is BlockReference reference)
                    || !(FurnitureStore.TryReadAny(tr, reference) is Furniture item) || !(FurnitureSurroundings.Box(tr, item, reference.BlockTableRecord) is FurnitureBox box))
                {
                    Clear();
                    return;
                }

                IReadOnlyList<Vector2> corners = FurnitureSurroundings.Placed(reference, box).Corners;
                if (item.View != FurnitureView.Plan)
                {
                    if (!(_faces is (Document read, ObjectId at, FurnitureFaceScene faces)) || !ReferenceEquals(read, doc) || at != db.CurrentSpaceId || !faces.Covers(corners))
                    {
                        faces = FurnitureFaceScene.Read(tr, db, InteriorRuntime.CurrentSettings(), corners);
                        _faces = (doc, db.CurrentSpaceId, faces);
                    }

                    StandingRoom? room = faces.RoomOf(corners, handle);
                    elevation = FurnitureFaceEdit.Elevation(corners, room);
                    dims = FurnitureDims.Around(faces.SceneOf(room, handle), corners);
                    height = FurniturePlaceJig.FaceText(doc.Editor);
                }
                else
                {
                    if (!(_cache is (Document cached, ObjectId space, FurnitureSurroundings data)) || !ReferenceEquals(cached, doc) || space != db.CurrentSpaceId)
                    {
                        data = FurnitureSurroundings.Read(tr, db, levelId);
                        _cache = (doc, db.CurrentSpaceId, data);
                    }

                    dims = FurnitureDims.Around(data.Scene(handle), corners, item.Elevation, FurnitureSurroundings.Top(item));
                    height = TextHeight(tr, db, levelId);
                }

                tr.Commit();
            }

            if (elevation is double real)
            {
                InteriorRuntime.FurniturePanel?.ShowElevation(handle, real);
            }

            if (dims.Count == 0)
            {
                Clear();
                return;
            }

            _shown = true;
            editor.Show(dims.Select(d => d.Dim).ToList(), height, (index, value) =>
            {
                FurnitureQuickPanelHost? panel = InteriorRuntime.FurniturePanel;
                if (panel?.IsEditing != true || index < 0 || index >= dims.Count || value < 0)
                {
                    return;
                }

                Vector2 move = dims[index].Direction * (dims[index].Dim.From.DistanceTo(dims[index].Dim.To) - value);
                if (move.Length < Tolerance.Length)
                {
                    return;
                }

                InteriorRuntime.PendingFurniturePatch = new FurnitureQuickPatch { MoveX = move.X, MoveY = move.Y };
                _commands.Send(InteriorCommandNames.FurnitureQuickEdit);
            });
        }

        /// <summary>Cao chữ dim tạm theo tỷ lệ tầng đang vẽ (cùng cỡ với tường / cửa).</summary>
        public static double TextHeight(Transaction tr, Database db, string levelId)
        {
            double height = SettingsRules.TextHeight(new LevelAnnotationScale(tr, db).Settings(InteriorRuntime.CurrentSettings(), levelId));
            return height > 0 ? height : 250;
        }
    }
}
