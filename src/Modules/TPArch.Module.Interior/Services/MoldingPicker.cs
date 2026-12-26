using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD.Interior;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Interior;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Module.Interior.Services
{
    /// <summary>
    /// BẤM vào một nét của chỉ trần = chọn cả dải (mép, gân, nét góc, biên dạng trên mặt cắt) → xóa, dời, chép, đổi màu, đổi layer như một món, không sót nét (spec
    /// interior/ceiling-molding.md "Bấm chọn"). Quét khung trúng mép chỉ cũng vậy. Muốn sửa riêng một nét: quét khung trúng riêng nét đó, hoặc Shift + bấm bỏ các nét khác ra. Các nét được thêm NGAY trong lúc AutoCAD nhận lần bấm,
    /// không đặt lại vùng chọn: chỗ bấm của tường, cửa đang chọn cùng còn nguyên.
    /// </summary>
    internal sealed class MoldingPicker : IDisposable
    {
        /// <summary>Cờ của sự kiện chọn khi chuột mới rê qua một nét, chưa bấm (không có tên trong <see cref="SelectionFlags"/>).</summary>
        private const int Hover = 1024;

        private static readonly RXClass PolylineClass = RXObject.GetClass(typeof(Polyline));

        private readonly Dictionary<Document, Picks> _docs = new Dictionary<Document, Picks>();

        /// <summary>Mọi nét người dùng đưa vào lệnh JOIN / PEDIT gần nhất: AutoCAD nối xong không cho biết những nét nào đã được chọn mà nó không nối.</summary>
        private sealed class Joining
        {
            public HashSet<ObjectId> Lines { get; private set; } = new HashSet<ObjectId>();

            public HashSet<ObjectId> Take()
            {
                HashSet<ObjectId> lines = Lines;
                Lines = new HashSet<ObjectId>();
                return lines;
            }
        }

        /// <summary>Vùng chọn lúc không có lệnh của một bản vẽ.</summary>
        private sealed class Picks
        {
            /// <summary>
            /// Các lần bấm (lần quét khung trúng mép: ghi góc đầu của khung) đã lấy đủ dải. AutoCAD kể lại CẢ vùng chọn mỗi khi có ai hỏi → lần bấm cũ không thêm nữa (người dùng đã Shift + bấm bỏ bớt nét).
            /// </summary>
            public HashSet<(ObjectId Id, Point3d At)> Clicks { get; } = new HashSet<(ObjectId, Point3d)>();

            /// <summary>Mọi đối tượng đang chọn (<see cref="HasEdgeOf"/>).</summary>
            public HashSet<ObjectId> Selected { get; } = new HashSet<ObjectId>();

            /// <summary>Nét trong khung vừa quét có phải mép chỉ không: AutoCAD kể lại vùng chọn nhiều lần, chỉ mở ra xem một lần.</summary>
            public Dictionary<ObjectId, bool> Edges { get; } = new Dictionary<ObjectId, bool>();

            public void Clear()
            {
                Clicks.Clear();
                Selected.Clear();
                Edges.Clear();
            }
        }

        public MoldingPicker()
        {
            foreach (Document doc in AcApp.DocumentManager)
            {
                Attach(doc);
            }

            AcApp.DocumentManager.DocumentCreated += OnDocumentCreated;
            AcApp.DocumentManager.DocumentToBeDestroyed += OnDocumentToBeDestroyed;
        }

        public void Dispose()
        {
            try
            {
                AcApp.DocumentManager.DocumentCreated -= OnDocumentCreated;
                AcApp.DocumentManager.DocumentToBeDestroyed -= OnDocumentToBeDestroyed;
                foreach (Document doc in _docs.Keys.ToList())
                {
                    Detach(doc);
                }
            }
            catch (System.Exception)
            {
                // AutoCAD đang đóng.
            }

            _docs.Clear();
        }

        /// <summary><paramref name="part"/> là nét vẽ theo mép và mép của nó cũng đang được chọn.</summary>
        public bool HasEdgeOf(Entity part)
        {
            Database? db = part.Database;
            return db != null && AcApp.DocumentManager.GetDocument(db) is Document doc && _docs.TryGetValue(doc, out Picks? picks) && picks.Selected.Count > 0
                && db.TryGetObjectId(new Handle(MoldingEntities.PartOwner(part)), out ObjectId edge) && picks.Selected.Contains(edge);
        }

        /// <summary>Các nét của lệnh nối vừa xong (rồi quên).</summary>
        public static HashSet<ObjectId> TakeJoined(Database db) => EditSync.Session<Joining>(db).Take();

        private void OnDocumentCreated(object sender, DocumentCollectionEventArgs e) => Attach(e.Document);

        private void OnDocumentToBeDestroyed(object sender, DocumentCollectionEventArgs e)
        {
            if (e.Document != null && _docs.ContainsKey(e.Document))
            {
                Detach(e.Document);
                _docs.Remove(e.Document);
            }
        }

        private void Attach(Document? doc)
        {
            if (doc != null && !_docs.ContainsKey(doc))
            {
                _docs[doc] = new Picks();
                doc.Editor.SelectionAdded += OnSelectionAdded;
                doc.ImpliedSelectionChanged += OnImpliedSelectionChanged;
                doc.CommandWillStart += OnCommandWillStart;
                doc.CommandEnded += OnCommandEnded;
                doc.CommandCancelled += OnCommandEnded;
                doc.CommandFailed += OnCommandEnded;
            }
        }

        private void Detach(Document doc)
        {
            doc.Editor.SelectionAdded -= OnSelectionAdded;
            doc.ImpliedSelectionChanged -= OnImpliedSelectionChanged;
            doc.CommandWillStart -= OnCommandWillStart;
            doc.CommandEnded -= OnCommandEnded;
            doc.CommandCancelled -= OnCommandEnded;
            doc.CommandFailed -= OnCommandEnded;
        }

        /// <summary>Vùng chọn lúc không có lệnh vừa đổi: hỏi lại để AutoCAD kể chỗ bấm (<see cref="OnSelectionAdded"/>); hết chọn thì quên các lần bấm cũ.</summary>
        private void OnImpliedSelectionChanged(object sender, EventArgs e)
        {
            if (sender is Document doc && string.IsNullOrEmpty(doc.CommandInProgress))
            {
                Recall(doc);
            }
        }

        /// <summary>Lệnh nối bắt đầu: nhớ các nét đang chọn sẵn; nét chọn trong lệnh thêm vào sau (<see cref="OnSelectionAdded"/>).</summary>
        private void OnCommandWillStart(object sender, CommandEventArgs e)
        {
            if (sender is Document doc && MoldingEditRules.IsJoin(e.GlobalCommandName) && _docs.TryGetValue(doc, out Picks? picks))
            {
                Joining joining = EditSync.Session<Joining>(doc.Database);
                joining.Take();
                joining.Lines.UnionWith(picks.Selected);
            }
        }

        /// <summary>Lệnh vừa dùng hết vùng chọn (bấm dải chỉ rồi JOIN, MOVE…): bấm lại đúng chỗ cũ là một lần bấm MỚI, lại lấy cả dải.</summary>
        private void OnCommandEnded(object sender, CommandEventArgs e)
        {
            if (sender is Document doc && _docs.TryGetValue(doc, out Picks? picks) && picks.Clicks.Count + picks.Selected.Count > 0)
            {
                Recall(doc);
            }
        }

        private void Recall(Document doc)
        {
            try
            {
                if (_docs.TryGetValue(doc, out Picks? picks) && doc.Editor.SelectImplied().Status != PromptStatus.OK)
                {
                    picks.Clear();
                }
            }
            catch (System.Exception ex)
            {
                InteriorRuntime.Logger?.Error("Không đọc được vùng chọn.", ex);
            }
        }

        /// <summary>Mép chỉ nằm trong khung vừa quét, như bấm vào nó ở góc đầu của khung.</summary>
        private static List<(ObjectId Id, Point3d At)> Framed(Document doc, IEnumerable<CrossingOrWindowSelectedObject> found, IDictionary<ObjectId, bool> edges)
        {
            List<CrossingOrWindowSelectedObject> lines = found.Where(o => o.ObjectId.ObjectClass.IsDerivedFrom(PolylineClass)).ToList();
            List<ObjectId> unseen = lines.Select(o => o.ObjectId).Where(id => !edges.ContainsKey(id)).Distinct().ToList();
            if (unseen.Count > 0)
            {
                using (Transaction tr = doc.TransactionManager.StartOpenCloseTransaction())
                {
                    unseen.ForEach(id => edges[id] = MoldingEntities.IsCarrier(tr.GetObject(id, OpenMode.ForRead)));
                    tr.Commit();
                }
            }

            return lines.Where(o => edges[o.ObjectId]).Select(o => (o.ObjectId, o.GetPickPoints() is { Length: > 0 } corners ? corners[0].PointOnLine : Point3d.Origin)).ToList();
        }

        /// <summary>Các nét còn thiếu của những dải vừa bấm, ghi luôn vào <paramref name="inside"/>.</summary>
        private static List<ObjectId> Rest(Document doc, IEnumerable<ObjectId> clicked, HashSet<ObjectId> inside)
        {
            using (Transaction tr = doc.TransactionManager.StartOpenCloseTransaction())
            {
                List<ObjectId> result = clicked.SelectMany(id => MoldingEntities.Whole(tr, id)).Where(inside.Add).ToList();
                tr.Commit();
                return result;
            }
        }

        private void OnSelectionAdded(object sender, SelectionAddedEventArgs e)
        {
            try
            {
                if (((int)e.Flags & Hover) != 0 || !(sender is Editor ed) || !_docs.TryGetValue(ed.Document, out Picks? picks))
                {
                    return;
                }

                bool standing = (e.Flags & SelectionFlags.PickfirstSet) != 0, idle = standing || string.IsNullOrEmpty(ed.Document.CommandInProgress);
                if (!idle && !MoldingPickRules.PicksWhole(ed.Document.CommandInProgress))
                {
                    if (MoldingEditRules.IsJoin(ed.Document.CommandInProgress))
                    {
                        EditSync.Session<Joining>(ed.Document.Database).Lines.UnionWith(e.Selection.GetObjectIds().Concat(e.AddedObjects.GetObjectIds()));
                    }

                    return;
                }

                List<(ObjectId Id, Point3d At)> clicks = e.AddedObjects.OfType<PickPointSelectedObject>().Where(p => p.ObjectId.ObjectClass.IsDerivedFrom(PolylineClass))
                    .Select(p => (p.ObjectId, p.PickPoint.PointOnLine)).ToList();
                if (idle || MoldingPickRules.FramePicksWhole(ed.Document.CommandInProgress))
                {
                    clicks.AddRange(Framed(ed.Document, e.AddedObjects.OfType<CrossingOrWindowSelectedObject>(), idle ? picks.Edges : new Dictionary<ObjectId, bool>()));
                }

                var inside = new HashSet<ObjectId>(e.AddedObjects.OfType<SelectedObject>().Select(o => o.ObjectId));
                if (standing)
                {
                    picks.Clicks.IntersectWith(clicks);
                    clicks = clicks.Where(picks.Clicks.Add).ToList();
                }
                else if (clicks.Count > 0)
                {
                    inside.UnionWith(e.Selection.GetObjectIds());
                }

                List<ObjectId> more = clicks.Count == 0 ? new List<ObjectId>() : Rest(ed.Document, clicks.Select(c => c.Id), inside);
                if (idle)
                {
                    if (standing)
                    {
                        picks.Selected.Clear();
                    }

                    picks.Selected.UnionWith(inside); // trước khi thêm nét: AutoCAD hỏi tay nắm ngay lúc thêm
                }

                foreach (ObjectId id in more)
                {
                    e.Add(new SelectedObject(id, SelectionMethod.NonGraphical, IntPtr.Zero));
                }
            }
            catch (System.Exception ex)
            {
                InteriorRuntime.Logger?.Error("Lỗi khi chọn cả dải chỉ.", ex); // không để lọt ra AutoCAD (hộp lỗi)
            }
        }
    }
}
