using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Core.Abstractions;
using TPArch.Core.Geometry;
using TPArch.Core.Interior;
using TPArch.Core.Settings;
using TPArch.Core.Walls;
using TPArch.Module.Walls.Services;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Module.Walls.Commands
{
    /// <summary>
    /// Dịch vụ tường cho bảng Triển khai phòng (TK3, module Công trình gọi trong lệnh TPA_ROOM_DEPLOY): tường bao phía ngoài biên (cùng quy tắc TPA_WALL_AROUND),
    /// sửa cửa (rộng giữ khoảng tới nách gần, cao, bậu). Mỗi lần gọi một transaction + tự nối + cập nhật bảng thống kê.
    /// </summary>
    public sealed partial class WallCommands
    {
        internal static bool BuildAroundFor(IReadOnlyList<Vector2> points, IReadOnlyList<double> bulges, string wallTypeId, out string error)
        {
            error = string.Empty;
            Document? doc = AcApp.DocumentManager.MdiActiveDocument;
            if (doc is null)
            {
                return false;
            }

            List<double> b = Enumerable.Range(0, points.Count).Select(i => bulges != null && i < bulges.Count ? bulges[i] : 0).ToList();
            List<string> errors = RoomGeometry.Validate(points, true, b);
            if (errors.Count > 0)
            {
                error = string.Join(" ", errors);
                return false;
            }

            ProjectSettings settings = WallsRuntime.Settings.GetCurrent();
            WallTemplate template = WallsRuntime.CurrentTemplate(settings);
            WallType? type = WallTypeRules.Find(WallsRuntime.Types?.Types ?? new List<WallType>(), wallTypeId);
            if (type != null)
            {
                WallTypeRules.ApplyTo(type, template);
            }

            template.Justification = Polyline2.SignedArea(RoomGeometry.Densify(points, b)) > 0 ? WallJustification.Left : WallJustification.Right;
            template.AxisOffset = 0;
            List<WallVertex> vertices = points.Select((p, i) => new WallVertex(p.X, p.Y, b[i])).ToList();
            try
            {
                Render(doc.Database, settings, r => r.Create(template.CreateWall(vertices, true, settings)));
            }
            catch (ArgumentException ex)
            {
                error = ex.Message;
                return false;
            }

            AutoJoin(doc.Editor, doc.Database, settings);
            return true;
        }

        internal static bool EditOpeningFor(string wallId, string openingId, double width, double height, double sill, out string error)
        {
            error = string.Empty;
            Document? doc = AcApp.DocumentManager.MdiActiveDocument;
            if (doc is null)
            {
                return false;
            }

            if (!(width > 0) || !(height > 0) || sill < 0)
            {
                error = "rộng / cao phải dương, bậu ≥ 0.";
                return false;
            }

            ProjectSettings settings = WallsRuntime.Settings.GetCurrent();
            var warnings = new List<string>();
            bool found = false;
            Render(doc.Database, settings, r =>
            {
                Transaction tr = doc.Database.TransactionManager.TopTransaction;
                WallItem? item = WallSelection.All(tr, doc.Database, warnings).FirstOrDefault(i => i.Wall.Id == wallId);
                WallOpening? opening = item?.Wall.Openings.FirstOrDefault(o => o.Id == openingId);
                if (item is null || opening is null)
                {
                    return;
                }

                if (Math.Abs(width - opening.Width) > Tolerance.Length)
                {
                    opening.Station = OpeningSync.ResizedCenter(item.Wall, opening, width); // giữ khoảng tới nách gần (ResizeCenter)
                    opening.Width = width;
                }

                opening.Height = height;
                opening.SillHeight = sill;
                r.Update((Entity)tr.GetObject(item.Id, OpenMode.ForWrite), item.Wall);
                found = true;
            });

            if (!found)
            {
                error = "không thấy cửa / tường (đã xóa?).";
                return false;
            }

            AutoJoin(doc.Editor, doc.Database, settings);
            return true;
        }
    }

    /// <summary><see cref="IWallBuilder"/> đăng ký ở <c>WallsModule</c>.</summary>
    internal sealed class WallBuilderService : IWallBuilder
    {
        public string CurrentWallTypeId => WallsRuntime.Types?.Current?.Id ?? string.Empty;

        public IReadOnlyList<WallType> WallTypes() => WallsRuntime.Types?.Types ?? new List<WallType>();

        public bool BuildAround(IReadOnlyList<Vector2> points, IReadOnlyList<double> bulges, string wallTypeId, out string error)
        {
            WallsRuntime.Host?.GetService<TPArch.Core.Abstractions.IGroupBlockEditor>()?.OpenWorkingLevel(); // tầng đã đóng block → mở để tường mới vào block khi Lưu
            return WallCommands.BuildAroundFor(points, bulges, wallTypeId, out error);
        }

        public bool EditOpening(string wallId, string openingId, double width, double height, double sill, out string error) =>
            WallCommands.EditOpeningFor(wallId, openingId, width, height, sill, out error);
    }
}
