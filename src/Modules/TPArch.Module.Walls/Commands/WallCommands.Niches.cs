using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Walls;
using TPArch.Core.Geometry;
using TPArch.Core.Settings;
using TPArch.Core.Walls;
using TPArch.Module.Walls.Services;
using TPArch.Module.Walls.ViewModels;
using TPArch.UI.State;

namespace TPArch.Module.Walls.Commands
{
    /// <summary>
    /// Hốc tường (spec <c>docs/specs/walls/niche.md</c>, người dùng chốt 18/12): đặt như cửa — rê dọc mặt tường / nét CAD, khoét vào trong tường, hút giữa; kích thước nhập MỘT lần
    /// trên mini panel (lần đầu tự hiện, sau đó nhớ — phím K mở lại); V = khung 2 điểm + sâu; N = hình bất kỳ từ nét người dùng vẽ. Mỗi hốc = một block <c>TPA_HOC_…</c> đứng riêng.
    /// </summary>
    public sealed partial class WallCommands
    {
        private const string NicheStatePrefix = "walls.niche.";

        [CommandMethod(WallCommandNames.NicheAdd)]
        public void NicheAdd()
        {
            Run("đặt hốc", (doc, ed, settings) =>
            {
                Database db = doc.Database;
                var warnings = new List<string>();
                List<NicheFace> faces = db.Run(tr => NicheFace.Collect(tr, db, warnings));
                PrintWarnings(ed, warnings);
                var jig = new NicheJig(faces, NicheTemplate(), PickTolerance(), TempDimDisplay.DefaultTextHeight())
                {
                    Flip = ToolState.GetFlag(NicheStatePrefix + "flip", false),
                };

                IDisposable? panel = null;
                void ShowPanel()
                {
                    if (panel != null && WallsRuntime.NichePanel?.IsPlacing == true)
                    {
                        return;
                    }

                    panel = WallsRuntime.NichePanel?.ShowPlace(jig.Niche, patch =>
                    {
                        if (patch.Flip)
                        {
                            jig.Flip = !jig.Flip;
                            ToolState.SetFlag(NicheStatePrefix + "flip", jig.Flip);
                        }
                        else
                        {
                            patch.ApplyTo(jig.Niche);
                            SaveNicheTemplate(jig.Niche);
                        }

                        jig.Solve();
                        CursorNudge.Nudge(); // hình tạm vẽ lại ngay (AGENTS mục 16)
                    });
                }

                if (!ToolState.GetFlag(NicheStatePrefix + "sized", false))
                {
                    ShowPanel(); // lần đầu: hiện bảng nhập kích thước; sau đó nhớ, K mở lại
                    ToolState.SetFlag(NicheStatePrefix + "sized", true);
                }

                int placed = 0;
                try
                {
                    while (true)
                    {
                        PromptResult result = ed.Drag(jig);
                        if (result.Status == PromptStatus.Keyword)
                        {
                            switch (result.StringResult)
                            {
                                case NicheJig.KeySize:
                                    ShowPanel();
                                    break;
                                case NicheJig.KeyFlip:
                                    jig.Flip = !jig.Flip;
                                    ToolState.SetFlag(NicheStatePrefix + "flip", jig.Flip);
                                    jig.Solve();
                                    break;
                                case NicheJig.KeyFrame:
                                    placed += NicheFromFrame(ed, db, settings, jig.Niche, faces) ? 1 : 0;
                                    break;
                                case NicheJig.KeyLines:
                                    placed += NicheFromLines(ed, db, settings, jig.Niche, faces) ? 1 : 0;
                                    break;
                            }

                            continue;
                        }

                        if (result.Status != PromptStatus.OK)
                        {
                            break;
                        }

                        if (!jig.HasPoint)
                        {
                            continue;
                        }

                        WallNiche niche = jig.Result();
                        niche.Id = WallNiche.CreateNew().Id;
                        db.Run(tr => NicheBlocks.Render(tr, db, settings, niche, null, jig.Origin, jig.Dir));
                        placed++;
                        if (jig.Face is null)
                        {
                            ed.WriteMessage("\nTP-Arch: hốc đặt tự do (không bám mặt tường nào) — dời bằng MOVE tới tường khi cần.");
                        }
                    }
                }
                finally
                {
                    panel?.Dispose();
                }

                if (placed > 0)
                {
                    ed.WriteMessage($"\nTP-Arch: đã đặt {placed} hốc.");
                    TPArch.UI.Feedback.Toasts.Success($"Đã đặt {placed} hốc tường", "niche");
                }
            });
        }

        [CommandMethod(WallCommandNames.NicheEdit, CommandFlags.UsePickSet | CommandFlags.Redraw)]
        public void NicheEdit()
        {
            Run("sửa hốc", (doc, ed, settings) =>
            {
                NichePanelHost? panel = WallsRuntime.NichePanel;
                NicheQuickPatch? patch = panel?.Pending;
                if (panel is null || patch is null || !ReferenceEquals(panel.Owner, doc))
                {
                    return;
                }

                panel.Pending = null;
                Database db = doc.Database;
                if (!db.TryGetObjectId(new Handle(panel.Handle), out ObjectId id) || id.IsErased)
                {
                    panel.Hide();
                    ed.WriteMessage("\nTP-Arch: hốc đang chọn không còn trong bản vẽ.");
                    return;
                }

                WallNiche? result = null;
                bool deleted = false;
                db.Run(tr =>
                {
                    if (!(tr.GetObject(id, OpenMode.ForRead) is BlockReference reference) || !(NicheEntities.Read(tr, reference) is WallNiche data))
                    {
                        return;
                    }

                    if (patch.Delete)
                    {
                        reference.UpgradeOpen();
                        reference.Erase();
                        deleted = true;
                        return;
                    }

                    PlacedNiche placed = NicheEntities.Placed(reference, data); // rộng / sâu theo co giãn, gốc theo lật (MIRROR) của người dùng
                    WallNiche niche = placed.Niche;
                    Vector2 origin = placed.Origin;
                    Vector2 dir = placed.Dir;
                    if (patch.Flip)
                    {
                        // Lật sang mặt kia: xoay 180° quanh giữa bề dày tường (hình tự do giữ nguyên, không soi gương); chưa biết bề dày → quay miệng hốc ngay tại chỗ.
                        origin = placed.End + (placed.Inward * Math.Max(0, niche.Thickness));
                        dir = -placed.Dir;
                    }
                    else
                    {
                        patch.ApplyTo(niche);
                    }

                    NicheBlocks.Place(tr, reference, origin, dir); // bỏ co giãn / soi gương cũ (số đã đọc vào dữ liệu)
                    NicheBlocks.Render(tr, db, settings, niche, reference, origin, dir);
                    result = niche;
                });

                if (deleted)
                {
                    panel.Hide();
                    ed.WriteMessage("\nTP-Arch: đã xóa hốc.");
                    return;
                }

                if (result != null)
                {
                    ed.SetImpliedSelection(new[] { id });
                    panel.ShowEdit(doc, id.Handle.Value, result);
                }
            });
        }

        /// <summary>Phím V: hai điểm miệng hốc + một điểm lấy độ sâu (phía trong tường). false = Esc / hỏng.</summary>
        private static bool NicheFromFrame(Editor ed, Database db, ProjectSettings settings, WallNiche template, IReadOnlyList<NicheFace> faces)
        {
            PromptPointResult first = ed.GetPoint(new PromptPointOptions("\nĐiểm đầu miệng hốc"));
            if (first.Status != PromptStatus.OK)
            {
                return false;
            }

            PromptPointResult second = ed.GetPoint(new PromptPointOptions("\nĐiểm cuối miệng hốc") { UseBasePoint = true, BasePoint = first.Value });
            if (second.Status != PromptStatus.OK)
            {
                return false;
            }

            PromptPointResult probe = ed.GetPoint(new PromptPointOptions("\nBấm phía trong tường (độ sâu)") { UseBasePoint = true, BasePoint = second.Value });
            if (probe.Status != PromptStatus.OK)
            {
                return false;
            }

            Point3d a = first.Value.TransformBy(ed.CurrentUserCoordinateSystem);
            Point3d b = second.Value.TransformBy(ed.CurrentUserCoordinateSystem);
            Point3d p = probe.Value.TransformBy(ed.CurrentUserCoordinateSystem);
            if (!(NicheRules.Frame(a.ToVector2(), b.ToVector2(), p.ToVector2()) is (Vector2 Origin, Vector2 Dir, double Width, double Depth) frame))
            {
                ed.WriteMessage("\nTP-Arch: hai điểm miệng hốc trùng nhau.");
                return false;
            }

            WallNiche niche = template.Clone();
            niche.Id = WallNiche.CreateNew().Id;
            niche.Shape = null;
            niche.Width = frame.Width;
            niche.Depth = frame.Depth;
            niche.Thickness = NicheRules.Opposite(frame.Origin, frame.Origin + (frame.Dir * frame.Width), frame.Dir.PerpendicularLeft(), faces.Select(f => f.Line));
            db.Run(tr => NicheBlocks.Render(tr, db, settings, niche, null, frame.Origin, frame.Dir));
            return true;
        }

        /// <summary>
        /// Phím N: chọn nét người dùng vẽ (Line / Pline / Arc nối liền một chuỗi hở) — hai đầu chuỗi = hai mép miệng hốc trên mặt tường → hốc hình bất kỳ; nét gốc được thay bằng block
        /// hốc (xóa). false = Esc / nét không thành chuỗi.
        /// </summary>
        private static bool NicheFromLines(Editor ed, Database db, ProjectSettings settings, WallNiche template, IReadOnlyList<NicheFace> faces)
        {
            var options = new PromptSelectionOptions { MessageForAdding = "\nChọn nét hình hốc (Line / Pline / Arc, hai đầu nằm trên mặt tường)" };
            var filter = new SelectionFilter(new[] { new TypedValue((int)DxfCode.Start, "LINE,LWPOLYLINE,ARC") });
            PromptSelectionResult selection = ed.GetSelection(options, filter);
            if (selection.Status != PromptStatus.OK || selection.Value is null)
            {
                return false;
            }

            ObjectId[] ids = selection.Value.GetObjectIds();
            List<IReadOnlyList<Vector2>> pieces = db.Run(tr => ids.Select(i => (IReadOnlyList<Vector2>)CurvePoints((Curve)tr.GetObject(i, OpenMode.ForRead))).ToList());
            List<Vector2>? chain = NicheRules.Chain(pieces);
            if (chain is null || !(NicheRules.FromChain(chain) is (Vector2 Origin, Vector2 Dir, List<NichePoint> Shape) shape))
            {
                ed.WriteMessage("\nTP-Arch: nét chọn chưa thành một hình hốc (cần nối liền, hở ở miệng, có chiều sâu).");
                TPArch.UI.Feedback.Toasts.Warning("Nét chưa thành hình hốc — nối liền, hở ở miệng");
                return false;
            }

            WallNiche niche = template.Clone();
            niche.Id = WallNiche.CreateNew().Id;
            niche.Shape = shape.Shape;
            NicheRules.Normalize(niche);
            niche.Thickness = NicheRules.Opposite(shape.Origin, shape.Origin + (shape.Dir * niche.Width), shape.Dir.PerpendicularLeft(), faces.Select(f => f.Line));
            db.Run(tr =>
            {
                NicheBlocks.Render(tr, db, settings, niche, null, shape.Origin, shape.Dir);
                foreach (ObjectId source in ids)
                {
                    tr.GetObject(source, OpenMode.ForWrite).Erase();
                }
            });
            ed.WriteMessage($"\nTP-Arch: {ids.Length} nét đã thành hốc (hình giữ trong block hốc; Ctrl+Z để lấy lại nét).");
            return true;
        }

        /// <summary>Điểm của một nét (WCS): Line = 2 đầu; Pline = đỉnh (cung chia nhỏ); Arc = chia nhỏ.</summary>
        private static List<Vector2> CurvePoints(Curve curve)
        {
            var points = new List<Vector2>();
            if (curve is Line line)
            {
                points.Add(line.StartPoint.ToVector2());
                points.Add(line.EndPoint.ToVector2());
                return points;
            }

            if (curve is Polyline polyline)
            {
                int n = polyline.NumberOfVertices;
                int last = polyline.Closed ? n : n - 1;
                points.Add(polyline.GetPoint2dAt(0).ToVector2());
                for (int i = 0; i < last; i++)
                {
                    if (Math.Abs(polyline.GetBulgeAt(i)) > 1e-9)
                    {
                        for (int k = 1; k < 12; k++)
                        {
                            points.Add(polyline.GetPointAtParameter(i + (k / 12.0)).ToVector2());
                        }
                    }

                    points.Add(polyline.GetPoint2dAt((i + 1) % n).ToVector2());
                }

                return points;
            }

            double start = curve.StartParam;
            double end = curve.EndParam;
            for (int k = 0; k <= 16; k++)
            {
                points.Add(curve.GetPointAtParameter(start + ((end - start) * k / 16.0)).ToVector2());
            }

            return points;
        }

        /// <summary>Kích thước hốc lần trước (nhớ trên máy — AGENTS mục 22).</summary>
        private static WallNiche NicheTemplate()
        {
            WallNiche niche = WallNiche.CreateNew();
            niche.Width = ToolState.GetNumber(NicheStatePrefix + "width", NicheRules.DefaultWidth);
            niche.Depth = ToolState.GetNumber(NicheStatePrefix + "depth", NicheRules.DefaultDepth);
            niche.Sill = ToolState.GetNumber(NicheStatePrefix + "sill", NicheRules.DefaultSill);
            niche.Height = ToolState.GetNumber(NicheStatePrefix + "height", NicheRules.DefaultHeight);
            niche.LintelTop = ToolState.GetFlag(NicheStatePrefix + "lintelTop", true);
            niche.LintelBottom = ToolState.GetFlag(NicheStatePrefix + "lintelBottom", false);
            return NicheRules.Normalize(niche);
        }

        private static void SaveNicheTemplate(WallNiche niche)
        {
            ToolState.SetNumber(NicheStatePrefix + "width", niche.Width);
            ToolState.SetNumber(NicheStatePrefix + "depth", niche.Depth);
            ToolState.SetNumber(NicheStatePrefix + "sill", niche.Sill);
            ToolState.SetNumber(NicheStatePrefix + "height", niche.Height);
            ToolState.SetFlag(NicheStatePrefix + "lintelTop", niche.LintelTop);
            ToolState.SetFlag(NicheStatePrefix + "lintelBottom", niche.LintelBottom);
        }
    }
}
