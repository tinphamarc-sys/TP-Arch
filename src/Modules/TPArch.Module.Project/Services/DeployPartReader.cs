using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Core.Interior;
using TPArch.Core.Project;
using TPArch.Core.Settings;
using TPArch.Core.Walls;
using TPArch.Module.Project.ViewModels;

namespace TPArch.Module.Project.Services
{
    /// <summary>Đọc số đang có của một cấu kiện triển khai cho mini panel Cấu kiện (C1c) — chỉ đọc, dùng chung bộ theo dõi (lúc rảnh) và lệnh áp (nạp lại).</summary>
    internal static class DeployPartReader
    {
        /// <summary>Hình là mặt bằng (chính / kịch bản) — không phải mặt cắt.</summary>
        public static bool IsPlanView(RoomDeploy deploy, string view) => !deploy.Elevations.Any(e => e.Name == view);

        /// <summary>
        /// Len / phào đang ẩn ở hình <paramref name="view"/>: mặt cắt = nét len / phào (mặc định hiện); mặt bằng = nét polyline sửa được (mặc định ẩn — spec "Len / phào tùy
        /// chỉnh").
        /// </summary>
        public static bool FinishHidden(RoomDeploy deploy, string view, bool skirting) => IsPlanView(deploy, view)
            ? !deploy.PartShown(view, skirting ? RoomDeployRules.SkirtingLinePart : RoomDeployRules.CorniceLinePart)
            : deploy.PartHidden(view, skirting ? RoomDeployRules.SkirtingPart : RoomDeployRules.CornicePart);

        /// <summary>Đặt ẩn / hiện len / phào của hình (như <see cref="FinishHidden"/>); true = có đổi.</summary>
        public static bool SetFinishHidden(RoomDeploy deploy, string view, bool skirting, bool hidden) => IsPlanView(deploy, view)
            ? deploy.SetPartHidden(view, skirting ? RoomDeployRules.SkirtingLinePart : RoomDeployRules.CorniceLinePart, !hidden)
            : deploy.SetPartHidden(view, skirting ? RoomDeployRules.SkirtingPart : RoomDeployRules.CornicePart, hidden);

        /// <summary>null = không còn phòng / bộ.</summary>
        public static DeployPartInfo? Info(Transaction tr, Database db, ProjectSettings settings, ProjectModel project, string kind, string roomId, string deployId, string view)
        {
            (ObjectId Id, RoomDeploy Deploy) found = ViewReader.All(tr, db).RoomDeploys.FirstOrDefault(d => d.Deploy.Id == deployId);
            if (found.Deploy is null)
            {
                return null;
            }

            var renderer = new ViewRenderer(tr, db, settings, project);
            var info = new DeployPartInfo
            {
                Kind = kind, RoomId = roomId, HideHangers = found.Deploy.PartHidden(view, RoomDeployRules.HangerPart),
                HideSkirting = FinishHidden(found.Deploy, view, skirting: true), HideCornice = FinishHidden(found.Deploy, view, skirting: false),
                OnPlan = IsPlanView(found.Deploy, view),
            };
            if (kind == DeployParts.PartnerWall)
            {
                PartnerBaseSettings partner = PartnerBaseStore.Read(tr, db);
                List<WallType> types = renderer.ReadWallTypes();
                info.WallTypes.AddRange(types.Select(t => new DeployChoice(t.Id, t.Label)));
                string current = partner.WallTypeId.Length > 0 && types.Any(t => t.Id == partner.WallTypeId)
                    ? partner.WallTypeId
                    : TPArch.UI.State.ToolState.GetString("deploy.wallType", string.Empty);
                info.WallTypeId = types.Any(t => t.Id == current) ? current : types.FirstOrDefault()?.Id ?? string.Empty;
                Room? owner = renderer.ReadRoom(found.Deploy.RoomId);
                info.Title = owner is null ? "Nền đối tác" : RoomDeployRules.RoomTitle(owner, found.Deploy) + " · nền đối tác";
                return info;
            }

            Room? room = renderer.ReadRoom(roomId);
            if (room is null)
            {
                return null;
            }

            info.Title = RoomDeployRules.RoomTitle(room, found.Deploy);
            info.SlabThickness = room.SlabThickness > 0 ? room.SlabThickness : settings.Construction?.SlabThickness > 0 ? settings.Construction.SlabThickness : 120; // như bộ dựng hình
            info.CeilingHeight = room.CeilingHeight;
            info.CeilingType = DeployParts.CeilingType(room);
            info.CeilingThickness = room.CeilingLayers.Count > 0 ? room.CeilingLayers[0].Thickness : room.CeilingThickness > 0 ? room.CeilingThickness : 9;
            info.FloorLayers.AddRange(DeployParts.EffectiveFloorLayers(room).Select(l => (l.Name, l.Thickness))); // một lớp chưa tách = như bộ dựng hình
            info.SkirtingHeight = room.SkirtingHeight;
            info.CorniceHeight = room.CorniceHeight;
            info.Zones.AddRange((room.CeilingZones ?? new List<CeilingZone>()).Select(z => (z.Raise, z.Cove))); // trần nâng cao (29/11)
            info.CoveWidth = CeilingRules.CoveWidth(room);
            info.CoveLip = CeilingRules.CoveLip(room);
            // Chỉ có khe vẽ tay (khung chữ nhật) → ô Rộng hiện đúng rộng khung đó.
            info.CurtainWidth = (room.CurtainRuns?.Count ?? 0) == 0 && room.CurtainSlots?.Select(CeilingRules.SlotWidth).FirstOrDefault(w => w != null) is double drawn
                ? Math.Round(drawn) : CeilingRules.CurtainWidth(room);
            info.CurtainDepth = CeilingRules.CurtainDepth(room);
            info.LedWidth = CeilingRules.LedWidth(room);
            info.LedDepth = CeilingRules.LedDepth(room);
            info.HasCurtain = (room.CurtainRuns?.Count ?? 0) > 0 || (room.CurtainSlots?.Count ?? 0) > 0;
            info.LedCount = room.LedLines?.Count ?? 0;
            return info;
        }
    }
}
