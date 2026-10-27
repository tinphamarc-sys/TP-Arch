using System.Collections.Generic;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Grids;
using TPArch.Core.Grids;
using TPArch.Core.Settings;
using TPArch.Core.Walls;
using TPArch.Module.Walls.Services;

namespace TPArch.Module.Walls.Commands
{
    /// <summary>
    /// G6 — tường đi theo lưới (spec grid-v2 "G6"): tường đã gắn nhịp (Áp tường lên lưới) dời hai đầu theo nút mới, giữ lệch tim; mất trục → giữ chỗ, bỏ gắn.
    /// Gọi từ lệnh lưu lưới của module Công trình (qua <see cref="GridFollowers"/>) → cùng bước UNDO. Logic ở Core <see cref="GridFollow.Wall"/>.
    /// </summary>
    public sealed partial class WallCommands
    {
        internal const string GridFollowLabel = "tường";

        internal static GridFollowCount CountGridFollow(Transaction tr, Database db, GridFollowContext context)
        {
            int move = 0, detach = 0;
            foreach (WallItem item in WallSelection.All(tr, db, new List<string>()))
            {
                Wall copy = WallStorage.Clone(item.Wall);
                switch (GridFollow.Wall(copy, context, out _))
                {
                    case GridFollowAction.Move:
                        move++;
                        break;
                    case GridFollowAction.Detach:
                        detach++;
                        break;
                }
            }

            return new GridFollowCount(GridFollowLabel, move, detach);
        }

        internal static GridFollowCount ApplyGridFollow(Document doc, GridFollowContext context, ICollection<string> warnings)
        {
            Database db = doc.Database;
            ProjectSettings settings = WallsRuntime.Settings.GetCurrent();
            int move = 0, detach = 0;
            WallRenderer renderer = Render(db, settings, r =>
            {
                Transaction tr = db.TransactionManager.TopTransaction;
                foreach (WallItem item in WallSelection.All(tr, db, new List<string>()))
                {
                    Wall backup = WallStorage.Clone(item.Wall);
                    GridFollowAction action = GridFollow.Wall(item.Wall, context, out string reason);
                    if (action == GridFollowAction.None)
                    {
                        continue;
                    }

                    if (action == GridFollowAction.Move && WallValidator.Validate(item.Wall) is IReadOnlyList<string> errors && errors.Count > 0)
                    {
                        // Không dời được (vd. cửa không còn vừa đoạn tường mới): giữ nguyên tường, vẫn gắn lưới.
                        warnings.Add($"Tường {item.Wall.Name}: không dời theo lưới được — {errors[0]}");
                        continue;
                    }

                    if (action == GridFollowAction.Detach)
                    {
                        warnings.Add($"Tường {backup.Name}: bỏ gắn lưới — {reason} (giữ nguyên chỗ).");
                        detach++;
                    }
                    else
                    {
                        move++;
                    }

                    r.Update((BlockReference)tr.GetObject(item.Id, OpenMode.ForWrite, false, true), item.Wall);
                }
            });

            foreach (string warning in renderer.Warnings)
            {
                warnings.Add(warning);
            }

            if (move > 0)
            {
                AutoJoin(doc.Editor, db, settings);
            }

            return new GridFollowCount(GridFollowLabel, move, detach);
        }
    }

    /// <summary>Đăng ký với <see cref="GridFollowers"/> ở <c>WallsModule</c>.</summary>
    internal sealed class WallGridFollower : IGridFollower
    {
        public IReadOnlyList<GridFollowCount> Count(Transaction tr, Database db, GridFollowContext context) =>
            new[] { WallCommands.CountGridFollow(tr, db, context) };

        public IReadOnlyList<GridFollowCount> Apply(Document doc, GridFollowContext context, ICollection<string> warnings) =>
            new[] { WallCommands.ApplyGridFollow(doc, context, warnings) };
    }
}
