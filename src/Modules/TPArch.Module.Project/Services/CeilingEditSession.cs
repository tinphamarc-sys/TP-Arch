using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Cad.AutoCAD.Selection;
using TPArch.Core.Abstractions;
using TPArch.Core.Geometry;
using TPArch.Core.Project;
using TPArch.Core.Settings;
using TPArch.Core.Walls;

namespace TPArch.Module.Project.Services
{
    /// <summary>
    /// Phiên sửa nét trần trên mặt bằng bằng dim ảo (spec deploy-components "Sửa nét trần bằng dim ảo" — người dùng chốt 4 câu 29/11):
    /// <list type="bullet">
    /// <item>Giật cấp / khe LED: lệnh <c>TPA_ROOM_DEPLOY_CEILING_EDIT</c> TÁCH polyline thành cạnh rời (cùng layer + thẻ nguồn), ẩn nét đứt hắt + nét sáng; mỗi cạnh một dim ảo
    /// (<see cref="ITempDimEditor"/> của module Tường — Tab / bấm số gõ như sửa tường) → <c>TPA_ROOM_DEPLOY_CEILING_EDGE</c> dời cạnh, hai cạnh kề kéo theo.</item>
    /// <item>Khe rèm: không tách — dim từ nét khe tới mặt tường (= rộng khe), gõ số = đổi rộng khe (đường panel Trần).</item>
    /// <item>Bỏ chọn (Esc / bấm ra ngoài) → kết thúc + gửi đồng bộ: đọc lại ghép cạnh rời thành polyline kín, mặt cắt cập nhật MỘT lần (câu 3: "Chỉ khi bỏ chọn").</item>
    /// </list>
    /// Trạng thái chỉ giữ handle (số), đọc bản vẽ bằng <c>doc.ReadOnly</c>.
    /// </summary>
    internal static class CeilingEditSession
    {
        public const string Zone = "zone";
        public const string Led = "led";
        public const string Curtain = "curtain";

        /// <summary>Chủ nét sáng: phiên sửa ẩn nét sáng cam trên các cạnh (người dùng: "ẩn nét đứt demo").</summary>
        public const string GlowOwner = "deploy.ceiling-edit";

        private static List<TempDim> _dims = new List<TempDim>();

        public static Document? Doc { get; private set; }

        public static string DeployId { get; private set; } = string.Empty;

        public static string View { get; private set; } = string.Empty;

        public static string Kind { get; private set; } = string.Empty;

        /// <summary>Vùng giật cấp (vòng kín) hay khe (chuỗi mở).</summary>
        public static bool Closed { get; private set; }

        /// <summary>Handle các cạnh rời theo thứ tự chuỗi (khe rèm: polyline khe).</summary>
        public static List<long> Handles { get; private set; } = new List<long>();

        /// <summary>Đơn vị giấy cho 1 mm thật của hình.</summary>
        public static double Unit { get; private set; } = 1;

        /// <summary>Lệnh khác vừa chạy trong phiên (MOVE, grip…): AutoCAD bỏ chọn sau lệnh → chọn lại các cạnh MỘT lần, không kết thúc phiên.</summary>
        public static bool HoldAfterCommand { get; set; }

        /// <summary>Dim đang hiện (lệnh dời cạnh lấy hướng / khoảng đo từ đây).</summary>
        public static IReadOnlyList<TempDim> Dims => _dims;

        /// <summary>Số vừa gõ trên dim (chỉ số dim, số mm) — lệnh dời cạnh lấy.</summary>
        public static (int Index, double Value)? PendingEdge { get; set; }

        public static bool Active => Doc != null;

        public static bool IsFor(Document? doc) => doc != null && ReferenceEquals(doc, Doc);

        public static void Start(Document doc, string deployId, string view, string kind, bool closed, IEnumerable<long> handles)
        {
            Doc = doc;
            DeployId = deployId ?? string.Empty;
            View = view ?? string.Empty;
            Kind = kind ?? string.Empty;
            Closed = closed;
            Handles = handles?.ToList() ?? new List<long>();
            HoldAfterCommand = false;
            PendingEdge = null;
            SelectionGlow.Focus(doc, GlowOwner, _ => Enumerable.Empty<(ObjectId, Autodesk.AutoCAD.Geometry.Matrix3d)>()); // không sáng các cạnh đang sửa
        }

        /// <summary>Mọi đối tượng chọn đều là cạnh của phiên.</summary>
        public static bool Owns(IEnumerable<ObjectId> ids) => ids.All(id => Handles.Contains(id.Handle.Value));

        public static void SetHandles(IEnumerable<long> handles) => Handles = handles.ToList();

        /// <summary>Các cạnh còn trong bản vẽ (theo thứ tự).</summary>
        public static List<ObjectId> LiveIds(Document doc)
        {
            var result = new List<ObjectId>();
            foreach (long handle in Handles)
            {
                if (doc.Database.TryGetObjectId(new Handle(handle), out ObjectId id) && !id.IsErased)
                {
                    result.Add(id);
                }
            }

            return result;
        }

        /// <summary>
        /// Tính lại + hiện dim ảo (đọc bản vẽ, không ghi): cạnh hiện tại → đỉnh chuỗi (<see cref="CeilingEditRules.ChainPoints"/>), đích = mặt hoàn thiện tường + nét trần khác của hình.
        /// Không còn cạnh nào → false (người gọi kết thúc phiên).
        /// </summary>
        public static bool Refresh(Document doc, ProjectService service)
        {
            if (!IsFor(doc))
            {
                return false;
            }

            List<ObjectId> live = LiveIds(doc);
            if (live.Count == 0)
            {
                ClearDims();
                return false;
            }

            ProjectSettings settings = ProjectRuntime.Settings?.GetCurrent() ?? new ProjectSettings();
            ProjectModel project = service.GetCurrent();
            Database db = doc.Database;
            (List<TempDim> Dims, double Unit, double Height)? result = doc.ReadOnly(tr =>
            {
                RoomDeploy? deploy = ViewReader.All(tr, db).RoomDeploys.Select(d => d.Deploy).FirstOrDefault(d => d.Id == DeployId);
                var renderer = new ViewRenderer(tr, db, settings, project);
                if (deploy is null || !(renderer.ReadDeploySource(deploy) is RoomDeploySource source))
                {
                    return ((List<TempDim>, double, double)?)null;
                }

                if (!(renderer.CeilingEditFrame(deploy, source, View, live, wallsOnly: Kind == Curtain) is (List<Segment2> targets, double unit, double height)))
                {
                    return null;
                }

                (List<Vector2> points, bool closed) = Shape(tr, live);
                return (CeilingEditRules.EdgeDims(points, closed, targets, unit), unit, height);
            });

            if (!(result is (List<TempDim> shown, double k, double textHeight)))
            {
                ClearDims();
                return true;
            }

            Unit = k;
            _dims = shown;
            ITempDimEditor? editor = ProjectRuntime.Host?.GetService<ITempDimEditor>();
            editor?.Show(_dims, textHeight, (index, value) =>
            {
                if (Kind == Curtain)
                {
                    ProjectRuntime.PartPanel?.Apply(new DeployPartPatch { CurtainWidth = value }); // gõ số = đổi rộng khe rèm (cùng đường panel Trần)
                    return;
                }

                PendingEdge = (index, value);
                EditSync.SendFollowUp(doc, ProjectCommandNames.RoomDeployCeilingEdge);
            });
            return true;
        }

        /// <summary>Đỉnh của chuỗi cạnh hiện tại (khe rèm: polyline khe).</summary>
        public static (List<Vector2> Points, bool Closed) Shape(Transaction tr, IEnumerable<ObjectId> ids)
        {
            var segments = new List<Segment2>();
            foreach (ObjectId id in ids)
            {
                DBObject obj = tr.GetObject(id, OpenMode.ForRead);
                if (obj is Line line)
                {
                    segments.Add(new Segment2(new Vector2(line.StartPoint.X, line.StartPoint.Y), new Vector2(line.EndPoint.X, line.EndPoint.Y)));
                }
                else if (obj is Polyline polyline)
                {
                    List<Vector2> points = Enumerable.Range(0, polyline.NumberOfVertices).Select(i => polyline.GetPoint2dAt(i)).Select(p => new Vector2(p.X, p.Y)).ToList();
                    return (points, polyline.Closed);
                }
            }

            return (CeilingEditRules.ChainPoints(segments, Closed), Closed);
        }

        /// <summary>Kết thúc phiên: ẩn dim + bỏ ẩn nét sáng; <paramref name="sync"/> = gửi đồng bộ (ghép cạnh rời → polyline, mặt cắt cập nhật).</summary>
        public static void End(Document? doc, bool sync)
        {
            if (!Active || (doc != null && !IsFor(doc)))
            {
                return;
            }

            Document owner = Doc!;
            bool zoneOrLed = Kind != Curtain;
            Doc = null;
            Handles = new List<long>();
            PendingEdge = null;
            HoldAfterCommand = false;
            ClearDims();
            SelectionGlow.ClearFocus(owner, GlowOwner);
            if (sync && zoneOrLed)
            {
                EditSync.SendFollowUp(owner, ProjectCommandNames.RoomDeploySync);
            }
        }

        /// <summary>Bản vẽ đóng: bỏ phiên, không gửi gì.</summary>
        public static void Forget(Document doc)
        {
            if (IsFor(doc))
            {
                Doc = null;
                Handles = new List<long>();
                ClearDims();
            }
        }

        /// <summary>Tên layer của vai trò nét trần (bảng ⚙ Tiêu chuẩn; chưa có dòng → tên mặc định).</summary>
        public static string LayerOf(string role, ProjectSettings settings) =>
            DeployLayers.SettingsLayerFor(role) is string id && settings.FindLayer(id) is LayerDefinition standard ? standard.Layer : DeployLayers.For(role).Name;

        private static void ClearDims()
        {
            _dims = new List<TempDim>();
            try
            {
                ProjectRuntime.Host?.GetService<ITempDimEditor>()?.Clear();
            }
            catch (System.Exception)
            {
                // Module Tường chưa nạp.
            }
        }
    }
}
