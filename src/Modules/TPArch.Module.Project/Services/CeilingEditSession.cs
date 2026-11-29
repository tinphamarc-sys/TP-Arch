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
    /// Phiên sửa nét trần trên mặt bằng bằng dim ảo (spec deploy-components "Sửa nét trần bằng dim ảo"). Lượt 2 (người dùng 29/11 — "click vào … không sửa gì mà esc ra, tool vẫn
    /// tự động vẽ lại gây quá lag … giải quyết triệt để"): BẤM CHỌN KHÔNG GHI GÌ vào bản vẽ —
    /// <list type="bullet">
    /// <item>polyline giữ nguyên (không tách cạnh, không xóa nét đứt hắt); chỉ hiện dim ảo (hình tạm, <see cref="ITempDimEditor"/> của module Tường) + tắt nét sáng cam;</item>
    /// <item>khung đo (mặt tường + nét trần khác của hình) đọc MỘT lần lúc bắt đầu, các lần làm mới chỉ đọc đỉnh polyline;</item>
    /// <item>gõ số → <c>TPA_ROOM_DEPLOY_CEILING_EDGE</c> dời đỉnh của CHÍNH polyline (nhẹ, không vẽ lại bộ); grip giữa cạnh của AutoCAD vẫn kéo từng cạnh;</item>
    /// <item>bỏ chọn: chưa sửa gì → không làm gì; đã sửa → đồng bộ MỘT lần (mặt cắt theo). Khe rèm: dim = rộng khe, gõ số đổi rộng khe (đường panel Trần).</item>
    /// </list>
    /// Trạng thái chỉ giữ handle (số), đọc bản vẽ bằng <c>doc.ReadOnly</c>.
    /// </summary>
    internal static class CeilingEditSession
    {
        public const string Zone = "zone";
        public const string Led = "led";
        public const string Curtain = "curtain";

        /// <summary>Chủ nét sáng: phiên sửa tắt nét sáng cam (người dùng: "bỏ các nét hiện demo thừa để giảm lag").</summary>
        public const string GlowOwner = "deploy.ceiling-edit";

        private static List<TempDim> _dims = new List<TempDim>();

        /// <summary>Đích đo (toạ độ giấy) + cao chữ — đọc một lần mỗi phiên.</summary>
        private static (List<Segment2> Targets, double TextHeight)? _frame;

        /// <summary>
        /// Mặt tường trên giấy theo hình (khóa bộ|hình) — đọc nguồn bộ (nặng: tường, nền đối tác…) MỘT lần rồi dùng lại cho các lần bấm sau; dấu = dấu nguồn bộ + chỗ / hệ số
        /// hình (mô hình đổi / hình dời → đọc lại).
        /// </summary>
        private static readonly Dictionary<string, (string Stamp, List<Segment2> Walls, double Unit, double TextHeight)> WallCache =
            new Dictionary<string, (string, List<Segment2>, double, double)>(StringComparer.Ordinal);

        public static Document? Doc { get; private set; }

        public static string DeployId { get; private set; } = string.Empty;

        public static string View { get; private set; } = string.Empty;

        public static string Kind { get; private set; } = string.Empty;

        /// <summary>Handle polyline nét trần đang sửa.</summary>
        public static long Handle { get; private set; }

        /// <summary>Đơn vị giấy cho 1 mm thật của hình.</summary>
        public static double Unit { get; private set; } = 1;

        /// <summary>Lệnh khác vừa chạy trong phiên (MOVE, grip…): AutoCAD bỏ chọn sau lệnh → chọn lại polyline MỘT lần, không kết thúc phiên.</summary>
        public static bool HoldAfterCommand { get; set; }

        /// <summary>Polyline đã bị sửa trong phiên (gõ số, grip, MOVE…) → bỏ chọn mới đồng bộ. Không sửa → không đồng bộ, không vẽ lại.</summary>
        public static bool Edited { get; set; }

        /// <summary>Dim đang hiện (lệnh dời cạnh lấy hướng / khoảng đo từ đây).</summary>
        public static IReadOnlyList<TempDim> Dims => _dims;

        /// <summary>Số vừa gõ trên dim (chỉ số dim, số mm) — lệnh dời cạnh lấy.</summary>
        public static (int Index, double Value)? PendingEdge { get; set; }

        public static bool Active => Doc != null;

        public static bool IsFor(Document? doc) => doc != null && ReferenceEquals(doc, Doc);

        public static void Start(Document doc, string deployId, string view, string kind, long handle)
        {
            Doc = doc;
            DeployId = deployId ?? string.Empty;
            View = view ?? string.Empty;
            Kind = kind ?? string.Empty;
            Handle = handle;
            HoldAfterCommand = false;
            Edited = false;
            PendingEdge = null;
            _frame = null;
            SelectionGlow.Focus(doc, GlowOwner, _ => Enumerable.Empty<(ObjectId, Autodesk.AutoCAD.Geometry.Matrix3d)>()); // không nét sáng cam chồng lên grip
        }

        /// <summary>Vùng chọn đúng là polyline của phiên.</summary>
        public static bool Owns(IReadOnlyList<ObjectId> ids) => ids.Count == 1 && ids[0].Handle.Value == Handle;

        /// <summary>Polyline của phiên còn trong bản vẽ.</summary>
        public static ObjectId? LiveId(Document doc) =>
            doc.Database.TryGetObjectId(new Handle(Handle), out ObjectId id) && !id.IsErased ? id : (ObjectId?)null;

        /// <summary>
        /// Hiện / làm mới dim ảo (chỉ đọc): lần đầu đọc khung đo (mặt tường + nét trần khác — đọc bộ triển khai), các lần sau chỉ đọc đỉnh polyline. Polyline không còn → false.
        /// </summary>
        public static bool Refresh(Document doc, ProjectService service)
        {
            if (!IsFor(doc) || !(LiveId(doc) is ObjectId id))
            {
                ClearDims();
                return false;
            }

            Database db = doc.Database;
            if (_frame is null)
            {
                ProjectSettings settings = ProjectRuntime.Settings?.GetCurrent() ?? new ProjectSettings();
                ProjectModel project = service.GetCurrent();
                string key = DeployId + "|" + View;
                (List<Segment2>, double, double)? frame = doc.ReadOnly(tr =>
                {
                    RoomDeploy? deploy = ViewReader.All(tr, db).RoomDeploys.Select(d => d.Deploy).FirstOrDefault(d => d.Id == DeployId);
                    DeployViewShift? shift = deploy?.ViewShifts.FirstOrDefault(v => v.Key == View);
                    if (deploy is null || shift is null)
                    {
                        return ((List<Segment2>, double, double)?)null;
                    }

                    var renderer = new ViewRenderer(tr, db, settings, project);
                    string stamp = deploy.SourceHash + "|" + shift.DrawnX.ToString("R") + "|" + shift.DrawnY.ToString("R") + "|" + shift.Magnify.ToString("R") + "|" + deploy.Scale.ToString("R");
                    if (!WallCache.TryGetValue(key, out var cached) || cached.Stamp != stamp)
                    {
                        if (!(renderer.ReadDeploySource(deploy) is RoomDeploySource source) || !(renderer.CeilingEditWalls(deploy, source, View) is (List<Segment2> walls, double k, double h)))
                        {
                            return null;
                        }

                        cached = (stamp, walls, k, h);
                        WallCache[key] = cached;
                    }

                    // Nét trần khác lấy từ danh sách nét của bộ (nhẹ); khe rèm chỉ đo tới mặt tường (= rộng khe).
                    List<Segment2> targets = cached.Walls.ToList();
                    if (Kind != Curtain)
                    {
                        targets.AddRange(renderer.CeilingEditLines(deploy, View, id));
                    }

                    return (targets, cached.Unit, cached.TextHeight);
                });

                if (!(frame is (List<Segment2> targets, double unit, double height)))
                {
                    ClearDims();
                    return true;
                }

                _frame = (targets, height);
                Unit = unit;
            }

            (List<Vector2> points, bool closed) = doc.ReadOnly(tr => Shape(tr, id));
            _dims = CeilingEditRules.EdgeDims(points, closed, _frame.Value.Targets, Unit);
            ITempDimEditor? editor = ProjectRuntime.Host?.GetService<ITempDimEditor>();
            editor?.Show(_dims, _frame.Value.TextHeight, (index, value) =>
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

        /// <summary>Đỉnh polyline nét trần (kín / mở).</summary>
        public static (List<Vector2> Points, bool Closed) Shape(Transaction tr, ObjectId id)
        {
            if (!(tr.GetObject(id, OpenMode.ForRead) is Polyline polyline))
            {
                return (new List<Vector2>(), false);
            }

            List<Vector2> points = Enumerable.Range(0, polyline.NumberOfVertices).Select(i => polyline.GetPoint2dAt(i)).Select(p => new Vector2(p.X, p.Y)).ToList();
            return (points, polyline.Closed);
        }

        /// <summary>Kết thúc phiên: ẩn dim + trả nét sáng. Trả true khi polyline ĐÃ bị sửa (người gọi đồng bộ một lần).</summary>
        public static bool End(Document? doc)
        {
            if (!Active || (doc != null && !IsFor(doc)))
            {
                return false;
            }

            Document owner = Doc!;
            bool edited = Edited && Kind != Curtain; // khe rèm đổi rộng qua lệnh panel (đã vẽ lại)
            Doc = null;
            Handle = 0;
            PendingEdge = null;
            HoldAfterCommand = false;
            Edited = false;
            _frame = null;
            ClearDims();
            SelectionGlow.ClearFocus(owner, GlowOwner);
            return edited;
        }

        /// <summary>Bản vẽ đóng: bỏ phiên, không gửi gì.</summary>
        public static void Forget(Document doc)
        {
            if (IsFor(doc))
            {
                Doc = null;
                Handle = 0;
                _frame = null;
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
