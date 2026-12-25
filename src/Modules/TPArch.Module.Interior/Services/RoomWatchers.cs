using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Interior;
using TPArch.Core.Interior;
using TPArch.Core.Persistence;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;
using Polyline = Autodesk.AutoCAD.DatabaseServices.Polyline;

namespace TPArch.Module.Interior.Services
{
    /// <summary>
    /// Hai việc theo dõi bản vẽ của module Nội thất:
    ///  - Bấm chọn tag phòng / đồ nội thất (chỉ một loại trong lựa chọn TP-Arch) khi không có lệnh → mini panel phòng (+ biên sáng) / đồ.
    ///  - Sau lệnh tường (TPA_WALL_*) mà bản vẽ có phòng → gửi TPA_ROOM_UPDATE (không hiện lệnh) để biên / diện tích / bảng khớp tường.
    /// </summary>
    internal sealed class RoomWatchers : IDisposable
    {
        private const int MaxObjects = 300;

        private readonly HashSet<Document> _attached = new HashSet<Document>();
        private bool _disposed;

        public RoomWatchers()
        {
            foreach (Document doc in AcApp.DocumentManager)
            {
                Attach(doc);
            }

            AcApp.DocumentManager.DocumentCreated += OnDocumentCreated;
            AcApp.DocumentManager.DocumentToBeDestroyed += OnDocumentToBeDestroyed;
            AcApp.DocumentManager.DocumentActivated += OnDocumentActivated;
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            try
            {
                AcApp.DocumentManager.DocumentCreated -= OnDocumentCreated;
                AcApp.DocumentManager.DocumentToBeDestroyed -= OnDocumentToBeDestroyed;
                AcApp.DocumentManager.DocumentActivated -= OnDocumentActivated;
                foreach (Document doc in _attached.ToList())
                {
                    Detach(doc);
                }
            }
            catch (System.Exception)
            {
                // AutoCAD đang đóng.
            }

            _attached.Clear();
        }

        private void Attach(Document? doc)
        {
            if (doc != null && _attached.Add(doc))
            {
                doc.ImpliedSelectionChanged += OnImpliedSelectionChanged;
                doc.CommandEnded += OnCommandEnded;
                doc.CommandCancelled += OnCommandCancelled;
                doc.CommandWillStart += OnCommandWillStart;
            }
        }

        private void Detach(Document doc)
        {
            doc.ImpliedSelectionChanged -= OnImpliedSelectionChanged;
            doc.CommandEnded -= OnCommandEnded;
            doc.CommandCancelled -= OnCommandCancelled;
            doc.CommandWillStart -= OnCommandWillStart;
        }

        private void OnDocumentCreated(object sender, DocumentCollectionEventArgs e) => Attach(e.Document);

        private void OnDocumentToBeDestroyed(object sender, DocumentCollectionEventArgs e)
        {
            if (e.Document != null && _attached.Remove(e.Document))
            {
                InteriorRuntime.FurnitureDims?.Reset(); // thả cảnh đã đọc của bản vẽ sắp đóng
                Detach(e.Document);
            }
        }

        private void OnDocumentActivated(object sender, DocumentCollectionEventArgs e)
        {
            InteriorRuntime.FurnitureDims?.Reset();
            RoomQuickPanelHost? panel = InteriorRuntime.Panel;
            if (panel?.IsEditing == true && !ReferenceEquals(panel.Owner, e.Document))
            {
                panel.Hide();
            }

            FurnitureQuickPanelHost? furniture = InteriorRuntime.FurniturePanel;
            if (furniture?.IsEditing == true && !ReferenceEquals(furniture.Owner, e.Document))
            {
                furniture.Hide();
            }

            foreach (MoldingPanelHost? molding in new[] { InteriorRuntime.MoldingPanel, InteriorRuntime.SkirtingPanel })
            {
                if (molding?.IsEditing == true && !ReferenceEquals(molding.Owner, e.Document))
                {
                    molding.Hide();
                }
            }
        }

        private void OnImpliedSelectionChanged(object sender, EventArgs e)
        {
            if (sender is Document doc && string.IsNullOrEmpty(doc.CommandInProgress))
            {
                Evaluate(doc);
            }
        }

        /// <summary>Lệnh bắt đầu → biên sáng tạm không còn đúng (vẽ lại khi lệnh xong nếu còn chọn).</summary>
        private void OnCommandWillStart(object sender, CommandEventArgs e)
        {
            RoomHighlight.Clear();
            InteriorRuntime.FurnitureDims?.Clear();
        }

        private void OnCommandCancelled(object sender, CommandEventArgs e)
        {
            if (sender is Document doc)
            {
                InteriorRuntime.FurnitureDims?.CommandDone(e.GlobalCommandName);
                Evaluate(doc);
            }
        }

        private void OnCommandEnded(object sender, CommandEventArgs e)
        {
            if (!(sender is Document doc))
            {
                return;
            }

            InteriorRuntime.FurnitureDims?.CommandDone(e.GlobalCommandName);
            Evaluate(doc);
            string name = e.GlobalCommandName ?? string.Empty;
            if (name.StartsWith("TPA_WALL", StringComparison.OrdinalIgnoreCase) && !name.EndsWith("SCHEDULE", StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    bool any;
                    using (Transaction tr = doc.TransactionManager.StartOpenCloseTransaction())
                    {
                        any = RoomReader.All(tr, doc.Database).Count > 0;
                        tr.Commit();
                    }

                    if (any)
                    {
                        EditSync.SendFollowUp(doc, InteriorCommandNames.RoomUpdate, false);
                    }
                }
                catch (System.Exception ex)
                {
                    InteriorRuntime.Logger?.Error("Không cập nhật được phòng sau lệnh tường.", ex);
                }
            }
        }

        private static void Evaluate(Document doc)
        {
            RoomQuickPanelHost? panel = InteriorRuntime.Panel;
            FurnitureQuickPanelHost? furniturePanel = InteriorRuntime.FurniturePanel;
            if (!ReferenceEquals(doc, AcApp.DocumentManager.MdiActiveDocument))
            {
                return;
            }

            try
            {
                List<(long Handle, Room Room)> rooms = Selected(doc, out List<(long Handle, Furniture Item)> furniture, out Dictionary<long, CeilingMolding> moldings, out bool others);
                bool roomsOnly = rooms.Count > 0 && furniture.Count == 0 && moldings.Count == 0 && !others;
                bool furnitureOnly = furniture.Count > 0 && rooms.Count == 0 && moldings.Count == 0 && !others;
                // Một / nhiều chỉ (polyline mép + nét gân; nét chỉ trên hình triển khai) — 21/12: chọn nhiều → sửa cả nhóm. Len (spec skirting.md) có panel riêng; chọn lẫn chỉ trần + len → không panel nào.
                bool floor = moldings.Count > 0 && moldings.Values.All(m => m.IsFloor);
                bool samePlace = floor || (moldings.Count > 0 && moldings.Values.All(m => !m.IsFloor));
                bool moldingOnly = samePlace && rooms.Count == 0 && furniture.Count == 0 && !others;
                MoldingPanelHost? moldingPanel = floor ? InteriorRuntime.SkirtingPanel : InteriorRuntime.MoldingPanel;
                foreach (MoldingPanelHost? host in new[] { InteriorRuntime.MoldingPanel, InteriorRuntime.SkirtingPanel })
                {
                    if (host?.IsEditing == true && (!moldingOnly || !ReferenceEquals(host, moldingPanel)))
                    {
                        host.Hide();
                    }
                }
                if (!roomsOnly && panel?.IsEditing == true)
                {
                    panel.Hide();
                }

                if (!furnitureOnly && furniturePanel?.IsEditing == true)
                {
                    furniturePanel.Hide();
                }

                if (furnitureOnly && furniture.Count == 1)
                {
                    InteriorRuntime.FurnitureDims?.Request(doc, furniture[0].Handle);
                }
                else
                {
                    InteriorRuntime.FurnitureDims?.Clear();
                }

                if (roomsOnly)
                {
                    panel?.ShowEdit(doc, rooms);
                }
                else if (furnitureOnly)
                {
                    furniturePanel?.ShowEdit(doc, furniture, FurnitureLibrary.Choices(doc.Database));
                }
                else if (moldingOnly)
                {
                    moldingPanel?.ShowEdit(doc, moldings.Select(m => (m.Key, m.Value)).ToList());
                }
            }
            catch (System.Exception ex)
            {
                InteriorRuntime.Logger?.Error("Lỗi khi nạp thông số phòng / đồ đang chọn.", ex);
            }
        }

        /// <summary>Phòng đang chọn; <paramref name="others"/> = có đối tượng TP-Arch khác (tường, cột…) → nhường bảng của chúng.</summary>
        private static List<(long Handle, Room Room)> Selected(Document doc, out List<(long Handle, Furniture Item)> furniture, out Dictionary<long, CeilingMolding> moldings, out bool others)
        {
            others = false;
            moldings = new Dictionary<long, CeilingMolding>();
            furniture = new List<(long Handle, Furniture Item)>();
            var result = new List<(long, Room)>();
            PromptSelectionResult selection = doc.Editor.SelectImplied();
            if (selection.Status != PromptStatus.OK || selection.Value is null || selection.Value.Count == 0 || selection.Value.Count > MaxObjects)
            {
                return result;
            }

            RXClass referenceClass = RXObject.GetClass(typeof(BlockReference));
            RXClass polylineClass = RXObject.GetClass(typeof(Polyline));
            RXClass lineClass = RXObject.GetClass(typeof(Line));
            Dictionary<string, ObjectId>? carriers = null; // nét chỉ trên hình triển khai → polyline chỉ gốc (đọc một lần khi cần)
            Dictionary<string, RoomItem>? byRoom = null;
            using (Transaction tr = doc.TransactionManager.StartOpenCloseTransaction())
            {
                foreach (ObjectId id in selection.Value.GetObjectIds())
                {
                    if (id.ObjectClass.IsDerivedFrom(polylineClass) || id.ObjectClass.IsDerivedFrom(lineClass))
                    {
                        DBObject curve = tr.GetObject(id, OpenMode.ForRead);
                        if (DeployTags.Read(curve) is TPArch.Core.Project.DeployTag tag)
                        {
                            // Nét chỉ trên mặt bằng / mặt cắt triển khai (CT3) → mini panel của chỉ trong mô hình (AGENTS mục 32: hình chép sửa thẳng mô hình).
                            if (string.Equals(tag.SourceKind, TPArch.Core.Project.DeployMoldingRules.SourceKind, StringComparison.Ordinal) && tag.SourceId.Length > 0)
                            {
                                carriers ??= MoldingEntities.Carriers(tr, doc.Database).GroupBy(c => c.Molding.Id).ToDictionary(g => g.Key, g => g.First().Id, StringComparer.Ordinal);
                                if (carriers.TryGetValue(tag.SourceId, out ObjectId carrier))
                                {
                                    SelectMolding(tr, doc.Database, tr.GetObject(carrier, OpenMode.ForRead), moldings);
                                }
                            }

                            continue;
                        }

                        SelectMolding(tr, doc.Database, curve, moldings);
                        continue;
                    }

                    if (!id.ObjectClass.IsDerivedFrom(referenceClass))
                    {
                        continue;
                    }

                    DBObject obj = tr.GetObject(id, OpenMode.ForRead);
                    if (RoomReader.TryRead(tr, obj) is Room room)
                    {
                        result.Add((id.Handle.Value, room));
                        continue;
                    }

                    if (FurnitureStore.TryReadAny(tr, obj) is Furniture item)
                    {
                        furniture.Add((id.Handle.Value, item));
                        continue;
                    }

                    DataEnvelope? envelope = EnvelopeStore.Read(tr, obj);
                    if (RoomLevelMarkStorage.TryRead(envelope) is RoomLevelMark mark)
                    {
                        // Bấm ký hiệu cos dưới tag → mini panel của phòng đó (AGENTS.md mục 32; nút mắt Cos ở đó).
                        byRoom ??= RoomReader.All(tr, doc.Database).GroupBy(r => r.Room.Id).ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal); // đọc một lần
                        byRoom.TryGetValue(mark.RoomId, out RoomItem? owner);
                        if (owner != null && result.All(r => r.Item1 != owner.Handle))
                        {
                            result.Add((owner.Handle, owner.Room));
                        }

                        continue;
                    }

                    if (envelope != null && envelope.Type.StartsWith("tpa.", StringComparison.Ordinal)
                        && !envelope.Type.EndsWith("schedule", StringComparison.Ordinal))
                    {
                        others = true;
                    }
                }

                tr.Commit();
            }

            return result.GroupBy(r => r.Item1).Select(g => g.First()).ToList(); // chọn cả tag lẫn cos của cùng phòng → một mục
        }

        /// <summary>Polyline mép chỉ trần hoặc nét gân của nó → chỉ đó (theo handle polyline mép).</summary>
        private static void SelectMolding(Transaction tr, Database db, DBObject obj, Dictionary<long, CeilingMolding> moldings)
        {
            long owner = MoldingEntities.IsCarrier(obj) ? obj.Handle.Value : MoldingEntities.PartOwner(obj);
            if (owner == 0 || moldings.ContainsKey(owner) || !db.TryGetObjectId(new Handle(owner), out ObjectId ownerId) || ownerId.IsErased)
            {
                return;
            }

            if (MoldingEntities.Read(tr, ownerId) is CeilingMolding molding)
            {
                moldings[owner] = molding;
            }
        }
    }
}
