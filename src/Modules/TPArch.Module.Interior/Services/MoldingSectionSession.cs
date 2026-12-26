using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Interior;
using TPArch.Cad.AutoCAD.Placement;
using TPArch.Cad.AutoCAD.Sections;
using TPArch.Core.Geometry;
using TPArch.Core.Interior;
using TPArch.Core.Sections;
using TPArch.Core.Settings;
using TPArch.UI.Feedback;
using Polyline = Autodesk.AutoCAD.DatabaseServices.Polyline;

namespace TPArch.Module.Interior.Services
{
    /// <summary>
    /// Vẽ chỉ trần / len trên mặt cắt, mặt đứng (spec ui/draw-any-view.md mục 10): bấm một lần trong phòng là xong cả dải giữa hai mặt tường; bấm sát tường (hoặc bắt điểm) thì bắt đầu từ góc đó, bấm
    /// tiếp các góc gấp, Enter xong (cách bấm nhiều điểm người dùng chốt 21/12, spec interior/ceiling-molding.md lượt 3). U lùi từng dải. Nét quanh chỗ vẽ đọc MỘT lần (AGENTS mục 33).
    /// </summary>
    internal sealed class MoldingSectionSession
    {
        private static readonly RXClass PolylineClass = RXObject.GetClass(typeof(Polyline));

        private readonly Document _doc;
        private readonly Editor _ed;
        private readonly Database _db;
        private readonly ProjectSettings _settings;
        private readonly MoldingTool _tool;
        private readonly CeilingMolding _template;
        private readonly MoldingPanelHost? _host;
        private readonly Func<bool> _typed;
        private readonly Stack<List<ObjectId>> _done = new Stack<List<ObjectId>>();
        private SectionSceneReader? _reader;
        private MoldingSectionJig? _jig;
        private MoldingRunJig? _run;
        private string _mode = MoldingDrawState.ModeSection;
        private bool _backward; // đang bấm từ tường phải sang trái: đầu bấm trước là đầu phải

        /// <param name="template">Chỉ mẫu đang rê — bảng nhỏ sửa thẳng vào đây.</param>
        /// <param name="typed">Điểm vừa nhận là số người dùng gõ.</param>
        public MoldingSectionSession(Document doc, ProjectSettings settings, MoldingTool tool, CeilingMolding template, MoldingPanelHost? host, Func<bool> typed)
        {
            _doc = doc ?? throw new ArgumentNullException(nameof(doc));
            _ed = doc.Editor;
            _db = doc.Database;
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _tool = tool ?? throw new ArgumentNullException(nameof(tool));
            _template = template ?? throw new ArgumentNullException(nameof(template));
            _host = host;
            _typed = typed ?? throw new ArgumentNullException(nameof(typed));
        }

        public bool IsActive => _jig != null;

        /// <summary>Số dải đang có trong bản vẽ từ lệnh này.</summary>
        public int Drawn => _done.Count;

        public string Hint => _run != null ? "bấm góc gấp, điểm cuối" : _mode == MoldingDrawState.ModeElevation ? "mặt đứng · bấm lên tường" : "mặt cắt · bấm trong phòng";

        /// <summary>Phím F / nút Lật: góc vừa bấm, hoặc biên dạng đang rê.</summary>
        public void Flip()
        {
            if (_run != null)
            {
                _run.FlipLast();
            }
            else if (_jig != null && _jig.Turn())
            {
                _tool.State.SectionFlip = _jig.Flip;
            }
        }

        /// <summary>Bảng nhỏ vừa đổi biên dạng, cỡ, kiểu đầu.</summary>
        public void Refresh()
        {
            if (_template.Run is MoldingRun ends)
            {
                Remember(ends.EndA, ends.EndB);
                if (_run != null)
                {
                    (_run.EndA, _run.EndB) = (ends.EndA, ends.EndB);
                }
            }

            _jig?.Rebuild();
        }

        /// <summary>Vẽ tới khi Enter / Esc (trả null) hoặc người dùng đổi cách vẽ (trả cách mới).</summary>
        public string? Run(string mode)
        {
            _mode = mode;
            if (_reader is null)
            {
                var watch = Stopwatch.StartNew();
                _reader = _doc.ReadOnly(tr => SectionSceneReader.Read(tr, _db, _settings));
                InteriorRuntime.Logger?.Info($"Vẽ {_tool.Noun} {mode}: đọc {_reader.Scene.Count} nét quanh chỗ vẽ trong {watch.ElapsedMilliseconds} ms.");
            }

            _template.Kind = MoldingKinds.Run; // bảng nhỏ hiện hai đầu của dải thay cho đầu Vát / Vuông của mặt bằng
            Head(false);
            _host?.RefreshDraw(_template, Hint);
            try
            {
                using (_jig = new MoldingSectionJig(_ed, _reader.Scene, _template, mode == MoldingDrawState.ModeElevation, _tool.State.SectionFlip, _typed))
                {
                    return Loop(_jig);
                }
            }
            finally
            {
                _jig = null;
                _template.Kind = MoldingKinds.Plan;
                _template.Run = null;
            }
        }

        private string? Loop(MoldingSectionJig jig)
        {
            while (true)
            {
                jig.CanUndo = _done.Count > 0;
                PromptResult result = _ed.Drag(jig);
                if (result.Status == PromptStatus.Keyword)
                {
                    switch (result.StringResult)
                    {
                        case MoldingSectionJig.KeyFlip:
                            Flip();
                            continue;
                        case MoldingSectionJig.KeyUndo:
                            Undo();
                            continue;
                        default:
                            return MoldingModeKeys.ModeOf(result.StringResult);
                    }
                }

                if (result.Status != PromptStatus.OK || !(jig.Spot is MoldingSpot spot))
                {
                    return null;
                }

                if (spot.IsWhole)
                {
                    Write(spot.Runs);
                }
                else if (!FromCorner(spot))
                {
                    return null;
                }

                jig.Restart();
            }
        }

        /// <summary>Đã bấm một góc: bấm tiếp góc gấp, điểm cuối; Enter ngay = một biên dạng. false = Esc.</summary>
        private bool FromCorner(MoldingSpot spot)
        {
            Point3d Steady(Point3d point)
            {
                if (_typed() || _jig!.IsPlace(point))
                {
                    return point; // gõ số hoặc bắt đúng một chỗ: giữ nguyên
                }

                double near = TentativePreview.PixelSize() * SectionSteering.HandPixels;
                return MoldingSpots.FaceNear(_reader!.Scene, _run!.Last.X, point.X, spot.Corner.Y, _template, near, _mode == MoldingDrawState.ModeElevation) is double x
                    ? new Point3d(x, point.Y, point.Z)
                    : point;
            }

            Head(spot.Flip);
            _run = new MoldingRunJig(spot.Corner, _template, spot.Flip, MoldingPreview.DashSize(_ed), Steady) { EndA = _template.Run!.EndA, EndB = _template.Run.EndB };
            bool free = _jig!.IsFree;
            _host?.RefreshDraw(_template, Hint);
            try
            {
                while (true)
                {
                    PromptResult step = _ed.Drag(_run);
                    switch (step.Status)
                    {
                        case PromptStatus.Keyword when step.StringResult == MoldingRunJig.KeyFlip:
                            _run.FlipLast();
                            break;
                        case PromptStatus.Keyword when step.StringResult == MoldingRunJig.KeyEnd:
                            _run.NextEnd();
                            _template.Run!.EndB = _run.EndB;
                            Remember(_run.EndA, _run.EndB);
                            _host?.RefreshDraw(_template, Hint);
                            break;
                        case PromptStatus.Keyword when step.StringResult == MoldingRunJig.KeyUndo:
                            if (!_run.Undo())
                            {
                                return true; // lùi hết → chọn lại góc
                            }

                            break;
                        case PromptStatus.OK:
                            if (!double.IsNaN(_run.Cursor.X))
                            {
                                _run.Add(_run.Cursor);
                            }

                            break;
                        case PromptStatus.None:
                            if (_run.Run(false) is MoldingRun run)
                            {
                                Write(new[] { run });
                            }
                            else
                            {
                                WriteProfile(_run.First, _run.Flip);
                                if (free)
                                {
                                    _jig.Face(_run.Flip);
                                    _tool.State.SectionFlip = _run.Flip; // chỗ trống: lần sau quay cùng phía
                                }
                            }

                            return true;
                        default:
                            return false;
                    }
                }
            }
            finally
            {
                _run = null;
                Head(false);
                _host?.RefreshDraw(_template, Hint);
            }
        }

        /// <summary>Đặt hai đầu đã nhớ (trái, phải) vào chỉ mẫu theo chiều đang bấm.</summary>
        private void Head(bool backward)
        {
            _backward = backward;
            (int left, int right) = _tool.State.Ends(_mode);
            _template.Run = new MoldingRun { EndA = backward ? right : left, EndB = backward ? left : right, Stations = new List<double> { 0, backward ? -1 : 1 } };
        }

        private void Remember(int first, int last) => _tool.State.SaveEnds(_mode, _backward ? last : first, _backward ? first : last);

        private void Write(IReadOnlyList<MoldingRun> runs)
        {
            var added = new List<ObjectId>();
            MoldingWriter.KeptLines = 0;
            _db.Run(tr =>
            {
                foreach (MoldingRun run in runs.Where(r => !Exists(tr, r)))
                {
                    added.Add(MoldingWriter.CreateRun(tr, _db, _settings, _db.CurrentSpaceId, run, Fresh()));
                }
            });
            MoldingWriter.ReportKept();
            if (added.Count == 0)
            {
                Toasts.Info($"Chỗ này đã có {_tool.Noun} — bấm chọn để đổi mẫu, đổi cỡ", _tool.Group);
                return;
            }

            _done.Push(added);
        }

        private void WriteProfile(Vector2 corner, bool flip)
        {
            CeilingMolding molding = Fresh();
            List<Vector2> outline = MoldingRules.SectionOutline(MoldingRules.Scaled(molding), corner, flip, molding.Away);
            _done.Push(new List<ObjectId> { _db.Run(tr => MoldingWriter.CreateSection(tr, _db, _settings, _db.CurrentSpaceId, outline, molding)) });
        }

        private CeilingMolding Fresh()
        {
            CeilingMolding molding = _template.Clone();
            molding.Id = Guid.NewGuid().ToString("N");
            return molding;
        }

        /// <summary>Đúng chỗ này đã có dải cùng cỡ (bấm hai lần một phòng không được sinh nét trùng).</summary>
        private bool Exists(Transaction tr, MoldingRun run)
        {
            bool Same(double a, double b) => Math.Abs(a - b) < 0.5;
            var space = (BlockTableRecord)tr.GetObject(_db.CurrentSpaceId, OpenMode.ForRead);
            foreach (ObjectId id in space)
            {
                if (!id.IsErased && id.ObjectClass.IsDerivedFrom(PolylineClass) && MoldingEntities.Read(tr, tr.GetObject(id, OpenMode.ForRead)) is CeilingMolding other
                    && other.Run is MoldingRun old && other.IsRun && old.Turn == 0 && other.IsFloor == _template.IsFloor && other.Profile.Code == _template.Profile.Code
                    && Same(other.Width, _template.Width) && Same(other.Height, _template.Height) && Same(old.OriginY, run.OriginY)
                    && Same(Math.Min(old.StartX, old.EndX), Math.Min(run.StartX, run.EndX)) && Same(Math.Max(old.StartX, old.EndX), Math.Max(run.StartX, run.EndX)))
                {
                    return true;
                }
            }

            return false;
        }

        private void Undo()
        {
            if (_done.Count == 0)
            {
                return;
            }

            List<ObjectId> ids = _done.Pop();
            MoldingWriter.KeptLines = 0;
            _db.Run(tr =>
            {
                foreach (ObjectId id in ids.Where(i => !i.IsErased))
                {
                    DBObject carrier = tr.GetObject(id, OpenMode.ForWrite);
                    MoldingWriter.Erased(tr, _db, carrier);
                    carrier.Erase();
                }
            });
            MoldingWriter.ReportKept();
        }
    }
}
