using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Placement;
using TPArch.Cad.AutoCAD.Sections;
using TPArch.Cad.AutoCAD.Shortcuts;
using TPArch.Core.Geometry;
using TPArch.Core.Palette;
using TPArch.Core.Project;
using TPArch.Core.Sections;
using TPArch.Core.Settings;
using TPArch.Core.Shortcuts;
using TPArch.UI.Feedback;
using TPArch.UI.QuickPanel;
using TPArch.UI.State;
using SectionType = TPArch.Core.Sections.SectionType;
using Vector2 = TPArch.Core.Geometry.Vector2;

namespace TPArch.Module.Components.Services
{
    /// <summary>
    /// Một lượt vẽ dầm / sàn / cột / tường / cửa / hốc / trần trên mặt cắt hoặc mặt đứng (spec docs/specs/ui/draw-any-view.md mục 3, 9, 12): rê → bấm là có hình đúng quy ước hình triển khai, tự chạm sàn, tự
    /// treo dưới sàn, tường tự hở quanh cửa, trần chạy từ tường này sang tường kia; phím một chạm + bảng nhỏ đổi tại chỗ; U lùi từng món. Nét quanh chỗ vẽ đọc MỘT lần lúc vào lệnh (AGENTS.md mục 33). Mọi lựa chọn nhớ trên máy theo loại + hình.
    /// </summary>
    internal sealed class SectionDrawSession
    {
        private const string StatePrefix = "components.section.";
        private const string ScaleKey = StatePrefix + "scale"; // chung mọi loại: một hình có một tỷ lệ

        private readonly Document _doc;
        private readonly Editor _ed;
        private readonly Database _db;
        private readonly ProjectSettings _settings;
        private readonly string _kind;
        private readonly string _name;
        private readonly Stack<(int Count, Action<Transaction, SectionWriter> Undo)> _done = new Stack<(int, Action<Transaction, SectionWriter>)>();
        private readonly HashSet<string> _warnings = new HashSet<string>(StringComparer.Ordinal);
        private SectionSceneReader _reader = null!;
        private SectionPartJig _jig = null!;
        private SectionSetup _setup = null!;
        private IReadOnlyList<SectionType> _types = Array.Empty<SectionType>();
        private string _view = DrawViews.Section;
        private int _drawn;

        public SectionDrawSession(Document doc, ProjectSettings settings, string kind)
        {
            _doc = doc ?? throw new ArgumentNullException(nameof(doc));
            _ed = doc.Editor;
            _db = doc.Database;
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _kind = kind;
            _name = SectionPartNames.InText(SectionPartNames.Of(kind));
        }

        private static SectionPartPanelHost? Panel => ComponentsRuntime.PartPanel;

        private bool IsHole => SectionHoleKinds.Is(_kind);

        private bool IsCeiling => _kind == SectionCeilingKinds.Ceiling;

        /// <summary>Vẽ tới khi Enter / Esc. false = người dùng vừa đổi về mặt bằng (bên gọi vẽ tiếp ở mặt bằng).</summary>
        public bool Run()
        {
            var watch = Stopwatch.StartNew();
            _reader = _doc.ReadOnly(tr => SectionSceneReader.Read(tr, _db, _settings, walls: IsHole || _kind == SolidKinds.Wall));
            ComponentsRuntime.Logger?.Info($"Vẽ {_name} {DrawViewState.Current}: đọc {_reader.Scene.Count} nét quanh chỗ vẽ trong {watch.ElapsedMilliseconds} ms.");
            using (var keys = new OneTouchKeys())
            using (_jig = new SectionPartJig(_ed, _reader.Scene, () => keys.Typed))
            {
                _jig.Options.DefaultHeight = SettingsRules.WallHeight(_settings);
                if (IsHole)
                {
                    _jig.Options.WallDepth = SectionTypeSource.WallDepth();
                }

                LoadView(DrawViewState.Current);
                _jig.Turned = () => Panel?.RefreshDraw(_setup.Part, _setup.FixedHeight, _jig.MouthLeft);
                keys.Bind(ToolActions.Cycle, NextAlign);
                keys.Bind(ToolActions.Distance, () => OneTouchKeys.SendKeyword(SectionPartJig.KeyDistance)); // lượt rê dừng → gõ số trên dim tạm
                if (_kind == SolidKinds.Beam || _kind == SolidKinds.Column || IsCeiling)
                {
                    keys.Bind(ToolActions.Rotate, Turn);
                }

                if (_kind == SectionHoleKinds.Opening)
                {
                    keys.Bind(ToolActions.Swing, Flip);
                }

                using (Panel?.ShowDraw(_setup.Part, _setup.FixedHeight, _jig.MouthLeft, Apply))
                {
                    try
                    {
                        return Loop(keys);
                    }
                    finally
                    {
                        Report();
                    }
                }
            }
        }

        private bool Loop(OneTouchKeys keys)
        {
            while (true)
            {
                PromptResult result = _ed.Drag(_jig);
                switch (result.Status)
                {
                    case PromptStatus.Keyword:
                        if (DrawViewKeys.ViewOf(result.StringResult) is string view)
                        {
                            DrawViewState.Current = view;
                            if (DrawViews.IsPlan(view))
                            {
                                return false;
                            }

                            LoadView(view);
                        }
                        else
                        {
                            Keyword(result.StringResult, keys);
                        }

                        break;
                    case PromptStatus.OK:
                        if (_jig.HasCursor)
                        {
                            Click(_jig.Cursor, keys.Typed);
                        }

                        break;
                    case PromptStatus.None when _jig.Gesture == SectionGesture.Path && _jig.Clicks.Count >= 2:
                        FinishPath(); // Enter khép sàn đang bấm; Enter lần nữa là xong lệnh
                        break;
                    default:
                        if (_jig.Gesture == SectionGesture.Path && CommandResume.IsPending(SectionTypeSource.Command(_kind)))
                        {
                            FinishPath(); // lệnh dừng để mở bảng kiểu: giữ phần đã bấm
                        }

                        return true;
                }
            }
        }

        private void LoadView(string view)
        {
            _view = view;
            _jig.SetView(view);
            _types = SectionTypeSource.Of(_kind);
            double scale = ToolState.GetNumber(ScaleKey, 0);
            scale = scale > 0 ? scale : _settings.DrawingScale;
            _setup = SectionSetup.Start(ToolState.GetObject<SectionSetup>(StateKey), _kind, view, _types, SectionTypeSource.CurrentId(_kind), scale);
            _setup.Part.Scale = scale;
            _jig.Options.Flip = IsHole && ToolState.GetFlag(FlipKey, false);
            Show();
        }

        /// <summary>Trần vẽ như nhau ở mặt cắt và mặt đứng → chung một bộ lựa chọn.</summary>
        private string StateKey => StatePrefix + _kind + (IsCeiling ? string.Empty : "." + _view);

        /// <summary>Miệng hốc, phía cửa mở (mặt cắt) theo phía con trỏ hay phía kia; cửa mặt đứng lật hay không: của lệnh, không phải của từng cửa.</summary>
        private string FlipKey => StateKey + ".flip";

        /// <summary>Hình rê + bảng nhỏ theo lựa chọn đang có.</summary>
        private void Show()
        {
            _jig.CanTurn = SectionTypeSource.CanTurn(_setup.Part, true);
            _jig.Set(_setup.Part, _setup.FixedHeight);
            Panel?.RefreshDraw(_setup.Part, _setup.FixedHeight, _jig.MouthLeft);
        }

        /// <summary>Một thay đổi trên bảng nhỏ / phím: áp, nhớ, hình rê vẽ lại ngay.</summary>
        private void Apply(SectionPartPatch patch)
        {
            if (patch.Flip && IsHole)
            {
                _jig.Options.Flip = !_jig.Options.Flip;
                ToolState.SetFlag(FlipKey, _jig.Options.Flip);
                _jig.Invalidate();
                CursorNudge.Nudge();
                return;
            }

            _setup.Apply(patch, _types, _jig.MouthLeft);
            if (_kind == SectionHoleKinds.Niche)
            {
                SectionTypeSource.KeepNiche(_setup.Part);
                _types = SectionTypeSource.Of(_kind);
                SectionPartEdits.Retype(_setup.Part, _types);
                (_setup.TypeId, _setup.Stamp) = (_types[0].Id, _types[0].Stamp);
            }
            else if (_setup.Part.TypeId.Length > 0)
            {
                SectionTypeSource.Use(_kind, _setup.Part.TypeId); // gõ cỡ trùng một kiểu có sẵn = chọn kiểu đó
            }

            if (IsCeiling)
            {
                SectionTypeSource.KeepCeiling(_setup.Part);
                _types = SectionTypeSource.Of(_kind);
            }

            if (patch.Scale is double scale && scale > 0)
            {
                ToolState.SetNumber(ScaleKey, scale);
            }

            ToolState.SetObject(StateKey, _setup.Slim());
            Show();
            CursorNudge.Nudge();
        }

        private void NextAlign()
        {
            SectionPart part = _setup.Part;
            if (part.IsHole && part.IsCut)
            {
                if (part.IsNiche)
                {
                    Apply(new SectionPartPatch { Flip = true });
                }
                else if (SectionHoles.CanPlace(part))
                {
                    int side = _jig.MouthLeft ? part.Align : -part.Align;
                    Apply(new SectionPartPatch { WallSide = side >= 1 ? -1 : side + 1 }); // trái → giữa → phải, đúng như đang thấy
                }
            }
            else if (part.IsSlab)
            {
                Apply(new SectionPartPatch { Align = part.Align > 0 ? 0 : 1 });
            }
            else if (part.IsCeiling)
            {
                if (SectionCeilings.CanCove(part.Ceiling))
                {
                    Apply(new SectionPartPatch { Cove = !SectionCeilings.HasCove(part.Ceiling) });
                }
            }
            else if (!part.IsRun)
            {
                Apply(new SectionPartPatch { Align = part.Align >= 1 ? -1 : part.Align + 1 });
            }
        }

        private void Turn()
        {
            if (_jig.CanTurn)
            {
                Apply(new SectionPartPatch { Turn = true });
            }
        }

        /// <summary>V: cửa mở sang phía kia (mặt cắt), lật trái – phải (mặt đứng).</summary>
        private void Flip()
        {
            if (SectionHoles.CanFlip(_setup.Part))
            {
                Apply(new SectionPartPatch { Flip = true });
            }
        }

        private void Keyword(string keyword, OneTouchKeys keys)
        {
            switch (keyword)
            {
                case SectionPartJig.KeyAlign:
                    NextAlign();
                    break;
                case SectionPartJig.KeyTurn:
                    Turn();
                    break;
                case SectionPartJig.KeyFlip:
                    Flip();
                    break;
                case SectionPartJig.KeyDistance:
                    TypeOnDim(keys);
                    break;
                case SectionPartJig.KeyUndo:
                    Undo();
                    break;
                case SectionPartJig.KeyLines:
                    keys.Paused = true; // đang chọn đối tượng: F, R, Tab là của AutoCAD
                    try
                    {
                        TakeLines();
                    }
                    finally
                    {
                        keys.Paused = false;
                    }

                    break;
            }
        }

        private void Click(Vector2 at, bool typed)
        {
            switch (_jig.Gesture)
            {
                case SectionGesture.Path:
                case SectionGesture.Run when _jig.Clicks.Count == 0:
                    _jig.Click(at);
                    break;
                case SectionGesture.Run:
                    if (_jig.BuildAt(SectionPlacer.RunEnd(_jig.Clicks[0], at, typed)) is SectionDraft run && Write(run))
                    {
                        _jig.Restart();
                    }

                    break;
                case SectionGesture.Place when _jig.Clicks.Count > 0: // trần ngoài phòng: đang bấm đầu kia
                    if (_jig.BuildAt(SectionPlacer.RunEnd(_jig.Clicks[0], at, typed)) is SectionDraft span && Write(span))
                    {
                        _jig.Restart();
                    }

                    break;
                default:
                    if (_jig.BuildAt(at) is SectionDraft draft)
                    {
                        Write(draft);
                    }
                    else if (IsHole)
                    {
                        _ed.WriteMessage("\nTP-Arch: chỗ này đã có cửa hoặc hốc.");
                    }
                    else if (IsCeiling && SectionCeilingPlacer.IsOpen(_reader.Scene, at, _jig.Options.Elevation))
                    {
                        _jig.Click(at); // không có hai mặt tường → bấm hai đầu trần
                    }
                    else if (IsCeiling)
                    {
                        int? target = SectionCeilingPlacer.Target(_reader.Scene, at);
                        _ed.WriteMessage(target is null ? "\nTP-Arch: chỗ này hẹp quá, không đủ chỗ cho " + SectionPartNames.InText(SectionPartNames.Of(_setup.Part)) + "."
                            : SectionCeilings.IsFree(_reader.Scene.Ceilings[target.Value].Part, _reader.Scene.Ceilings[target.Value].Outline) ? "\nTP-Arch: trần này đã sửa thành hình khác. Bấm chọn trần rồi bấm một ô hình để dựng lại."
                            : _setup.Part.TypeId == SectionCeilingKinds.Flat ? "\nTP-Arch: phòng này đã có trần. Bấm chọn trần để sửa."
                            : "\nTP-Arch: trần này không còn chỗ cho " + SectionPartNames.InText(SectionCeilingKinds.Name(_setup.Part.TypeId)) + " ở đây.");
                    }

                    break;
            }
        }

        private void FinishPath()
        {
            if (_jig.Finished() is SectionDraft draft)
            {
                Write(draft);
            }

            _jig.Restart();
        }

        /// <summary>
        /// Ghi hình vừa bấm; sàn / dầm vẽ sau thì món đang đứng dưới nhường phần nằm trong nó; cửa, hốc thì tường hở ra; tường vẽ qua cửa đang đứng riêng thì hở sẵn. false = chỗ này đã có đúng hình đó.
        /// </summary>
        private bool Write(SectionDraft draft)
        {
            if (draft.Target is int target)
            {
                return Extend(target, draft);
            }

            SectionPart part = SectionPlacer.Finish(_setup.Part, draft);
            bool wall = part.IsWall && part.IsCut;
            if (_reader.Has(part.Kind, draft.Outline) || (wall && _reader.Scene.Walls.HasWall(draft.Outline)))
            {
                _ed.WriteMessage($"\nTP-Arch: chỗ này đã có {_name} y hệt.");
                return false;
            }

            var edits = new List<SectionEdit>();
            _db.Run(tr =>
            {
                var writer = new SectionWriter(tr, _db, _settings);
                SectionWallSet walls = _reader.Scene.Walls.Copy();
                List<Vector2> outline = draft.Outline;
                if (part.IsHole)
                {
                    (part, outline) = walls.Cut(int.MaxValue, part, outline, adapt: false); // hình rê đã theo bề dày tường
                }

                var made = new SectionEdit { Id = writer.Create(ObjectId.Null, part, outline), After = part };
                edits.Add(made);
                if (part.IsHole)
                {
                    edits.AddRange(writer.Rebuild(walls, _reader.IdOf, _db.CurrentSpaceId));
                }
                else if (wall)
                {
                    edits.AddRange(TakeHoles(tr, writer, made.Id));
                }

                foreach (ObjectId other in Under(part, outline))
                {
                    if (Trim(tr, writer, other, part, outline) is SectionEdit trimmed)
                    {
                        edits.Add(trimmed);
                    }
                }

                Reload(tr, edits);
                _warnings.UnionWith(writer.Warnings);
            });

            SectionTypeSource.Used(_kind, part.TypeId);
            Done(1, (tr, writer) =>
            {
                writer.Revert(edits);
                Reload(tr, edits);
            });
            return true;
        }

        /// <summary>Phòng đã có trần: giật cấp, khe rèm, khe LED thêm thẳng vào trần đó (vẫn một nét bao, khung xương và ty treo theo hình mới).</summary>
        private bool Extend(int target, SectionDraft draft)
        {
            var edits = new List<SectionEdit>();
            _db.Run(tr =>
            {
                if (Open(tr, _reader.IdOf(target)) is Polyline carrier && SectionEntities.ReadActual(tr, carrier) is SectionPart before && draft.Fitted is SectionPart after)
                {
                    var writer = new SectionWriter(tr, _db, _settings);
                    edits.Add(writer.Change(carrier, before, after, draft.Outline));
                    Reload(tr, edits);
                    _warnings.UnionWith(writer.Warnings);
                }
            });

            if (edits.Count == 0)
            {
                return false;
            }

            Done(1, (tr, writer) =>
            {
                writer.Revert(edits);
                Reload(tr, edits);
            });
            return true;
        }

        /// <summary>Tường vừa có thêm: các cửa, hốc đang đứng riêng trên chỗ đó khoét nó ngay.</summary>
        private List<SectionEdit> TakeHoles(Transaction tr, SectionWriter writer, ObjectId wall)
        {
            _reader.Put(tr, wall);
            SectionWallSet walls = _reader.Scene.Walls.Copy();
            return writer.Rebuild(walls, _reader.IdOf, _db.CurrentSpaceId, walls.Take(_reader.KeyOf(wall)));
        }

        /// <summary>Các món vừa đổi: bộ nét quanh chỗ vẽ theo đúng bản vẽ.</summary>
        private void Reload(Transaction tr, IEnumerable<SectionEdit> edits)
        {
            foreach (ObjectId id in edits.Select(e => e.Id).Distinct())
            {
                _reader.Put(tr, id);
            }
        }

        /// <summary>Món đang có mà đỉnh nằm trong sàn (dầm) vừa vẽ: dầm, cột, tường dưới sàn; cột, tường dưới dầm.</summary>
        private List<ObjectId> Under(SectionPart part, IReadOnlyList<Vector2> outline)
        {
            if (!part.IsSlab && !part.IsBeam)
            {
                return new List<ObjectId>();
            }

            double x0 = outline.Min(p => p.X), x1 = outline.Max(p => p.X);
            return _reader.Parts
                .Where(p => p.Value.Kind == SolidKinds.Wall || p.Value.Kind == SolidKinds.Column || (part.IsSlab && p.Value.Kind == SolidKinds.Beam))
                .Where(p => p.Value.Outline.Any(v => v.X >= x0 && v.X <= x1) && SectionPlacer.TrimUnder(p.Value.Outline, outline) != null)
                .Select(p => p.Key).ToList();
        }

        private static SectionEdit? Trim(Transaction tr, SectionWriter writer, ObjectId id, SectionPart solid, IReadOnlyList<Vector2> outline)
        {
            if (!(Open(tr, id) is Polyline carrier) || PolylineShapes.HasArc(carrier) || !(SectionEntities.Read(tr, carrier) is SectionPart before) || before.IsCut != solid.IsCut
                || !(SectionPlacer.TrimUnder(PolylineShapes.Vertices(carrier), outline) is (List<Vector2> trimmed, double cover)))
            {
                return null;
            }

            SectionPart after = before.Clone();
            if (after.IsBeam)
            {
                after.Cover += cover; // cao dầm vẫn tính từ mặt sàn
            }
            else
            {
                after.Height = Math.Max(0, after.Height - cover);
            }

            return writer.Change(carrier, before, after, trimmed);
        }

        /// <summary>
        /// N Từ nét: polyline kín có sẵn (của người dùng, của đối tác) thành cấu kiện ngay tại chỗ, giữ nguyên hình; sàn, trần còn nhận LINE / polyline hở làm đường mặt sàn, mặt dưới trần (trần: cả nét dốc, ARC). Vẽ trước, định
        /// nghĩa sau (AGENTS.md mục 34). Cửa, hốc: nằm trên tường thì tường hở đúng hình đó, không ép theo bề dày tường.
        /// </summary>
        private void TakeLines()
        {
            bool open = _kind == SolidKinds.Slab || IsCeiling;
            PromptSelectionResult picked = _ed.GetSelection(
                new PromptSelectionOptions
                {
                    MessageForAdding = !open ? "\nChọn polyline kín" : IsCeiling ? "\nChọn nét mặt dưới trần hoặc polyline kín" : "\nChọn polyline kín hoặc nét mặt sàn",
                    RejectObjectsOnLockedLayers = true,
                },
                new SelectionFilter(new[] { new TypedValue((int)DxfCode.Start, !open ? "LWPOLYLINE" : IsCeiling ? "LWPOLYLINE,LINE,ARC" : "LWPOLYLINE,LINE") }));
            if (picked.Status != PromptStatus.OK || picked.Value is null)
            {
                return;
            }

            var adopted = new List<(ObjectId Id, PolylineSnapshot Before)>();
            var bands = new List<(ObjectId Id, ObjectId Source)>();
            var edits = new List<SectionEdit>();
            int skipped = 0;
            _db.Run(tr =>
            {
                var writer = new SectionWriter(tr, _db, _settings);
                foreach (ObjectId id in picked.Value.GetObjectIds())
                {
                    var entity = (Entity)tr.GetObject(id, OpenMode.ForRead);
                    if (LayerLinetypeScales.HasToolData(entity))
                    {
                        skipped++; // đã là đối tượng của tool
                        continue;
                    }

                    SectionPart part = _setup.Part.Clone();
                    part.Cover = 0;
                    if (IsCeiling)
                    {
                        Extents3d box = entity.GeometricExtents;
                        part.Ceiling!.Spans = new List<SectionCeilingSpan> { new SectionCeilingSpan(Math.Max(1, box.MaxPoint.X - box.MinPoint.X)) }; // nét của người dùng nói hình, không phải mẫu đang chọn
                    }

                    if (entity is Polyline polyline)
                    {
                        var before = new PolylineSnapshot(polyline);
                        if (writer.Adopt(polyline, part, p => SectionPartEdits.Retype(p, _types)))
                        {
                            adopted.Add((id, before));
                            continue;
                        }
                    }

                    if (open && Path(entity) is List<BulgePoint> path && Band(part, path) is List<BulgePoint> band)
                    {
                        ObjectId created = writer.Create(entity.OwnerId, part, band);
                        entity.UpgradeOpen();
                        entity.Erase();
                        bands.Add((created, id));
                        continue;
                    }

                    skipped++;
                }

                foreach (ObjectId id in adopted.Select(a => a.Id).Concat(bands.SelectMany(b => new[] { b.Id, b.Source })))
                {
                    _reader.Put(tr, id);
                }

                if (IsHole)
                {
                    edits.AddRange(Seat(writer, adopted.Select(a => a.Id)));
                }
                else if (IsCeiling)
                {
                    Hang(tr, writer, adopted.Select(a => a.Id).Concat(bands.Select(b => b.Id)));
                }
                else if (_kind == SolidKinds.Wall && _setup.Part.IsCut)
                {
                    foreach (ObjectId id in adopted.Select(a => a.Id))
                    {
                        List<SectionEdit> taken = TakeHoles(tr, writer, id);
                        Reload(tr, taken);
                        edits.AddRange(taken);
                    }
                }

                Reload(tr, edits);
                _warnings.UnionWith(writer.Warnings);
            });

            if (skipped > 0)
            {
                _ed.WriteMessage($"\nTP-Arch: bỏ qua {skipped} nét {(!open ? "hở" : IsCeiling ? "chạy lùi" : "cong")} hoặc đã là đối tượng của tool.");
            }

            if (adopted.Count + bands.Count == 0)
            {
                return;
            }

            Done(adopted.Count + bands.Count, (tr, writer) =>
            {
                writer.Revert(edits);
                Reload(tr, edits);
                foreach ((ObjectId id, PolylineSnapshot before) in adopted)
                {
                    if (Open(tr, id) is Polyline line)
                    {
                        writer.GiveBack(line, before);
                    }

                    _reader.Put(tr, id);
                }

                foreach ((ObjectId id, ObjectId source) in bands)
                {
                    if (Open(tr, id) is Polyline line)
                    {
                        writer.Erase(line);
                    }

                    _reader.Remove(id);
                    tr.GetObject(source, OpenMode.ForWrite, true, true).Erase(false);
                    _reader.Put(tr, source);
                }
            });
        }

        /// <summary>Cửa, hốc vừa nhận từ nét: tường quanh đó hở ra, lanh tô và khung vẽ theo.</summary>
        private List<SectionEdit> Seat(SectionWriter writer, IEnumerable<ObjectId> ids)
        {
            SectionWallSet walls = _reader.Scene.Walls.Copy();
            var moves = new List<SectionHoleMove>();
            foreach (int key in ids.Select(_reader.KeyOf))
            {
                if (walls.Holes.TryGetValue(key, out (SectionPart Part, List<Vector2> Outline) hole))
                {
                    moves.Add(new SectionHoleMove(key, hole.Part, walls.Faced(hole.Part, hole.Outline)) { Adapt = false });
                }
            }

            List<SectionHoleChange> changes = walls.Move(moves);
            foreach (SectionHoleChange change in changes)
            {
                change.Part.Hole!.Sill = SectionPlacer.SillOf(change.Part, change.Outline, _reader.Scene) ?? change.Part.Hole.Sill;
            }

            return writer.Rebuild(walls, _reader.IdOf, _db.CurrentSpaceId, changes);
        }

        /// <summary>Trần vừa nhận từ nét: cao tính từ sàn, ty treo tới đáy sàn trên.</summary>
        private void Hang(Transaction tr, SectionWriter writer, IEnumerable<ObjectId> ids)
        {
            foreach (ObjectId id in ids)
            {
                _reader.Remove(id); // không tự treo vào chính nó
                if (Open(tr, id) is Polyline carrier && SectionEntities.ReadActual(tr, carrier) is SectionPart before)
                {
                    SectionPart after = before.Clone();
                    SectionCeilingPlacer.Measure(after, PolylineShapes.Loop(carrier), _reader.Scene);
                    writer.Apply(carrier, before, after, null); // hình của người dùng giữ nguyên, kể cả cạnh cong
                }

                _reader.Put(tr, id);
            }
        }

        /// <summary>Nét hở thành hình kín: đường mặt sàn → bản sàn, nét mặt dưới trần → tấm trần (số đo ghi vào <paramref name="part"/>).</summary>
        private List<BulgePoint>? Band(SectionPart part, List<BulgePoint> path)
        {
            if (!IsCeiling)
            {
                bool curved = path.Take(path.Count - 1).Any(p => Math.Abs(p.Bulge) > 1e-6); // nét hở: bulge đỉnh cuối không có nghĩa
                return curved ? null : SectionShapes.Band(path.Select(p => p.Point).ToList(), part.Width, part.Align <= 0)?.Select(p => new BulgePoint(p, 0)).ToList();
            }

            List<BulgePoint>? board = SectionCeilings.FromPath(path, part.Width);
            if (board != null)
            {
                SectionCeilingPlacer.Measure(part, board, null);
            }

            return board;
        }

        /// <summary>Đường mặt sàn, mặt dưới trần của LINE, ARC, polyline hở; khác → null.</summary>
        private static List<BulgePoint>? Path(Entity entity)
        {
            switch (entity)
            {
                case Line line:
                    return new List<BulgePoint> { new BulgePoint(line.StartPoint.ToVector2(), 0), new BulgePoint(line.EndPoint.ToVector2(), 0) };
                case Arc arc:
                    return new List<BulgePoint> { new BulgePoint(arc.StartPoint.ToVector2(), Math.Tan(arc.TotalAngle / 4) * (arc.Normal.Z < 0 ? -1 : 1)), new BulgePoint(arc.EndPoint.ToVector2(), 0) };
                case Polyline polyline when !polyline.Closed:
                    return PolylineShapes.Loop(polyline);
                default:
                    return null;
            }
        }

        /// <summary>U: bỏ điểm vừa bấm, không có thì bỏ món vừa vẽ.</summary>
        private void Undo()
        {
            if (_jig.Back() || _done.Count == 0)
            {
                return;
            }

            (int count, Action<Transaction, SectionWriter> undo) = _done.Pop();
            _db.Run(tr => undo(tr, new SectionWriter(tr, _db, _settings)));
            _drawn -= count;
            _jig.CanUndo = _done.Count > 0;
            _jig.Invalidate();
        }

        private void Done(int count, Action<Transaction, SectionWriter> undo)
        {
            _done.Push((count, undo));
            _drawn += count;
            _jig.CanUndo = true;
            _jig.Invalidate(); // món vừa vẽ thành "bên cạnh" của món kế
        }

        /// <summary>Tab: gõ số ngay trên dim tạm (khoảng trống hai bên → đặt luôn; dài → điểm cuối; cao, cao đáy → giữ cho các món sau). Tab trong ô = dim kế.</summary>
        private void TypeOnDim(OneTouchKeys keys)
        {
            List<SectionDim> dims = _jig.Draft?.Dims.Where(d => d.Value >= 1).ToList() ?? new List<SectionDim>();
            if (dims.Count == 0)
            {
                _ed.WriteMessage("\nTP-Arch: rê vào bản vẽ trước — chưa có số để gõ.");
                return;
            }

            double? typed = null;
            int at = 0;
            for (int turn = 0; turn < 12; turn++)
            {
                SectionDim dim = dims[at];
                using (TransientPreview frozen = _jig.Freeze(dim.Key)) // lượt rê đã dừng: giữ hình + dim đứng yên trong lúc gõ
                {
                    _ed.UpdateScreen();
                    if (!(_jig.Label(dim.Key) is Point3d label) || !(ScreenPoints.Of(_ed, label, _jig.Cursor) is System.Windows.Point screen))
                    {
                        typed = Ask(keys, dim.Key == SectionDim.Height ? "Cao" : dim.Key == SectionDim.Sill ? "Cao đáy" : dim.Key == SectionDim.Length ? "Dài" : IsSpan(dim.Key) ? "Rộng" : "Khoảng cách", dim.Value);
                        break;
                    }

                    (double? number, bool next) = DimInputBox.Ask(screen.X, screen.Y, dim.Value.ToString("0", CultureInfo.InvariantCulture));
                    if (!next)
                    {
                        typed = number;
                        break;
                    }
                }

                at = (at + 1) % dims.Count;
            }

            if (typed is double value)
            {
                Take(dims[at].Key, value);
            }
        }

        /// <summary>Số "rộng rìa / khe" trên dim tạm của trần.</summary>
        private static bool IsSpan(string key) => key.StartsWith(SectionCeilings.SpanPrefix, StringComparison.Ordinal);

        private void Take(string key, double value)
        {
            if (IsSpan(key))
            {
                Apply(new SectionPartPatch { CeilingKey = key, CeilingValue = value }); // giữ cho các lần vẽ sau
                return;
            }

            if (key == SectionDim.Height)
            {
                Apply(value > 0 ? new SectionPartPatch { Height = value } : new SectionPartPatch { Touch = true });
                return;
            }

            if (key == SectionDim.Sill)
            {
                Apply(new SectionPartPatch { Sill = value }); // giữ cho các món sau, như cao
                return;
            }

            if (!(SectionPlacer.CursorFor(_jig.Part, _jig.Draft, key, value, _jig.Cursor, _jig.Clicks) is Vector2 at))
            {
                return;
            }

            Click(at, false);
        }

        /// <summary>Không tính được chỗ trên màn hình → hỏi ở dòng lệnh; thả phím một chạm để gõ được chữ số.</summary>
        private double? Ask(OneTouchKeys keys, string what, double current)
        {
            keys.Paused = true;
            try
            {
                PromptDoubleResult result = _ed.GetDistance(new PromptDistanceOptions($"\n{what} <{current.ToString("0.#", CultureInfo.InvariantCulture)}>: ")
                {
                    AllowNegative = false,
                    AllowNone = true,
                    DefaultValue = current,
                    UseDefaultValue = true,
                });
                return result.Status == PromptStatus.OK ? result.Value : (double?)null;
            }
            finally
            {
                keys.Paused = false;
            }
        }

        private void Report()
        {
            foreach (string warning in _warnings)
            {
                _ed.WriteMessage("\n  ! " + warning);
            }

            if (_drawn > 0)
            {
                string text = "vẽ " + (IsCeiling ? string.Empty : _drawn + " ") + $"{_name} trên {DrawViews.Name(_view).ToLowerInvariant()}"; // trần: mỗi lần bấm có khi chỉ là thêm một khe
                _ed.WriteMessage("\nTP-Arch: đã " + text + ". Bấm chọn để sửa trên bảng nhỏ.");
                Toasts.Success("Đã " + text, "section.draw");
            }
        }

        /// <summary>Mở ghi món còn sống (layer khóa vẫn sửa được — món do chính lệnh này vẽ).</summary>
        private static Polyline? Open(Transaction tr, ObjectId id) => id.IsNull || id.IsErased ? null : tr.GetObject(id, OpenMode.ForWrite, false, true) as Polyline;
    }
}
