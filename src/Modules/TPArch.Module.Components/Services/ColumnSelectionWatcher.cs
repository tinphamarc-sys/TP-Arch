using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using ColumnType = TPArch.Core.Components.ColumnType;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
using TPArch.Core.Components;
using TPArch.Core.Geometry;
using TPArch.Core.Persistence;
using TPArch.Core.Walls;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;
using Column = TPArch.Core.Components.Column;

namespace TPArch.Module.Components.Services
{
    /// <summary>
    /// Bấm chọn cấu kiện khi không có lệnh (R3a cột, R3b dầm): chỉ cột → mini panel cột (TPA_COLUMN_QUICKEDIT); chỉ dầm → mini panel dầm
    /// (TPA_BEAM_QUICKEDIT); chỉ sàn → mini panel sàn (TPA_SLAB_QUICKEDIT). Lựa chọn có tường TP-Arch → nhường bảng tường; lẫn cột + dầm → không hiện bảng nào. ESC / bỏ chọn → ẩn bảng. Sau mỗi lệnh xem lại
    /// lựa chọn. Chỉ đọc bản vẽ (transaction mở-đóng), không ghi gì.
    /// </summary>
    internal sealed class ComponentSelectionWatcher : IDisposable
    {
        /// <summary>Chọn quá nhiều đối tượng (quét cả bản vẽ) thì bỏ qua cho nhanh.</summary>
        private const int MaxObjects = 300;

        private readonly HashSet<Document> _attached = new HashSet<Document>();
        private bool _disposed;

        public ComponentSelectionWatcher()
        {
            DocumentCollection documents = AcApp.DocumentManager;
            foreach (Document doc in documents)
            {
                Attach(doc);
            }

            documents.DocumentCreated += OnDocumentCreated;
            documents.DocumentToBeDestroyed += OnDocumentToBeDestroyed;
            documents.DocumentActivated += OnDocumentActivated;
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
                // AutoCAD đang đóng: bỏ qua.
            }

            _attached.Clear();
        }

        private void Attach(Document? doc)
        {
            if (doc != null && _attached.Add(doc))
            {
                doc.ImpliedSelectionChanged += OnImpliedSelectionChanged;
                doc.CommandEnded += OnCommandEnded;
                doc.CommandCancelled += OnCommandEnded;
            }
        }

        private void Detach(Document doc)
        {
            doc.ImpliedSelectionChanged -= OnImpliedSelectionChanged;
            doc.CommandEnded -= OnCommandEnded;
            doc.CommandCancelled -= OnCommandEnded;
        }

        private void OnDocumentCreated(object sender, DocumentCollectionEventArgs e) => Attach(e.Document);

        private void OnDocumentToBeDestroyed(object sender, DocumentCollectionEventArgs e)
        {
            if (e.Document != null && _attached.Remove(e.Document))
            {
                Detach(e.Document);
            }
        }

        /// <summary>Đổi bản vẽ → cột đang sửa thuộc bản vẽ cũ: ẩn bảng.</summary>
        private void OnDocumentActivated(object sender, DocumentCollectionEventArgs e)
        {
            ColumnQuickPanelHost? panel = ComponentsRuntime.ColumnPanel;
            if (panel?.IsEditing == true && !ReferenceEquals(panel.Owner, e.Document))
            {
                panel.Hide();
            }

            BeamQuickPanelHost? beams = ComponentsRuntime.BeamPanel;
            if (beams?.IsEditing == true && !ReferenceEquals(beams.Owner, e.Document))
            {
                beams.Hide();
            }

            SlabQuickPanelHost? slabs = ComponentsRuntime.SlabPanel;
            if (slabs?.IsEditing == true && !ReferenceEquals(slabs.Owner, e.Document))
            {
                slabs.Hide();
            }
        }

        private void OnImpliedSelectionChanged(object sender, EventArgs e)
        {
            // Trong lệnh AutoCAD tự xóa chọn → không coi là ESC; xem lại khi lệnh xong.
            if (sender is Document doc && string.IsNullOrEmpty(doc.CommandInProgress))
            {
                Evaluate(doc);
            }
        }

        private void OnCommandEnded(object sender, CommandEventArgs e)
        {
            if (sender is Document doc)
            {
                Evaluate(doc);
            }
        }

        private static void Evaluate(Document doc)
        {
            ColumnQuickPanelHost? columnPanel = ComponentsRuntime.ColumnPanel;
            BeamQuickPanelHost? beamPanel = ComponentsRuntime.BeamPanel;
            SlabQuickPanelHost? slabPanel = ComponentsRuntime.SlabPanel;
            if (!ReferenceEquals(doc, AcApp.DocumentManager.MdiActiveDocument))
            {
                return;
            }

            try
            {
                Selection selected = Read(doc);
                bool single = selected.Kinds == 1 && !selected.HasWalls;
                bool columnsOnly = single && selected.Columns.Count > 0;
                bool beamsOnly = single && selected.Beams.Count > 0;
                bool slabsOnly = single && selected.Slabs.Count > 0;
                if (!slabsOnly && slabPanel?.IsEditing == true)
                {
                    slabPanel.Hide();
                }

                if (!columnsOnly && columnPanel?.IsEditing == true)
                {
                    columnPanel.Hide();
                }

                if (!beamsOnly && beamPanel?.IsEditing == true)
                {
                    beamPanel.Hide();
                }

                if (columnsOnly)
                {
                    columnPanel?.ShowEdit(doc, selected.Columns, LevelText(ComponentsRuntime.CurrentLevel()));
                }
                else if (beamsOnly)
                {
                    beamPanel?.ShowEdit(doc, selected.Beams);
                }
                else if (slabsOnly)
                {
                    slabPanel?.ShowEdit(doc, selected.Slabs, LevelText(ComponentsRuntime.CurrentLevel()));
                }
            }
            catch (System.Exception ex)
            {
                ComponentsRuntime.Logger?.Error("Lỗi khi nạp thông số cấu kiện đang chọn.", ex);
            }
        }

        /// <summary>"Tầng 1: 0 → 3600" (gợi ý ô "theo tầng").</summary>
        internal static string LevelText(LevelSpan level) =>
            (level.Name.Length > 0 ? level.Name + ": " : "Tầng đang vẽ: ") + $"{level.Bottom:0} → {level.Top:0}";

        private static Selection Read(Document doc)
        {
            var result = new Selection();
            PromptSelectionResult selection = doc.Editor.SelectImplied();
            if (selection.Status != PromptStatus.OK || selection.Value is null || selection.Value.Count == 0
                || selection.Value.Count > MaxObjects)
            {
                return result;
            }

            RXClass referenceClass = RXObject.GetClass(typeof(BlockReference));
            using (Transaction tr = doc.TransactionManager.StartOpenCloseTransaction())
            {
                var beams = new List<(long Handle, Beam Beam)>();
                foreach (ObjectId id in selection.Value.GetObjectIds())
                {
                    if (!id.ObjectClass.IsDerivedFrom(referenceClass))
                    {
                        // Tường nét rời (ADR-0021): nét tim / vùng gộp / hatch → nhường bảng tường.
                        DBObject loose = tr.GetObject(id, OpenMode.ForRead);
                        if (TPArch.Cad.AutoCAD.Walls.WallEntities.IsWall(tr, loose) || TPArch.Cad.AutoCAD.Walls.WallEntities.RegionTag(loose) != null)
                        {
                            result.HasWalls = true;
                        }

                        continue;
                    }

                    DBObject obj = tr.GetObject(id, OpenMode.ForRead);
                    if (ColumnReader.TryRead(tr, obj) is Column column)
                    {
                        result.Columns.Add((id.Handle.Value, column));
                        continue;
                    }

                    if (BeamReader.TryRead(tr, obj) is Beam beam)
                    {
                        beams.Add((id.Handle.Value, beam));
                        continue;
                    }

                    if (SlabReader.TryRead(tr, obj) is Slab slab)
                    {
                        result.Slabs.Add((id.Handle.Value, slab));
                        continue;
                    }

                    DataEnvelope? envelope = EnvelopeStore.Read(tr, obj);
                    if (envelope != null && string.Equals(envelope.Type, WallStorage.DataType, StringComparison.Ordinal))
                    {
                        result.HasWalls = true;
                    }
                }

                if (beams.Count > 0)
                {
                    var obstacles = new Dictionary<string, List<IReadOnlyList<Vector2>>>(StringComparer.Ordinal);
                    foreach ((long handle, Beam beam) in beams)
                    {
                        if (!obstacles.TryGetValue(beam.LevelId, out List<IReadOnlyList<Vector2>>? columns))
                        {
                            columns = BeamRenderer.ColumnObstacles(tr, doc.Database, beam.LevelId);
                            obstacles[beam.LevelId] = columns;
                        }

                        result.Beams.Add((handle, beam, BeamRules.ClearLength(beam, columns)));
                    }
                }

                tr.Commit();
            }

            return result;
        }

        private sealed class Selection
        {
            public List<(long Handle, Column Column)> Columns { get; } = new List<(long Handle, Column Column)>();

            public List<(long Handle, Beam Beam, double ClearLength)> Beams { get; } = new List<(long Handle, Beam Beam, double ClearLength)>();

            public List<(long Handle, Slab Slab)> Slabs { get; } = new List<(long Handle, Slab Slab)>();

            public bool HasWalls { get; set; }

            /// <summary>Số LOẠI cấu kiện có trong lựa chọn (cột / dầm / sàn).</summary>
            public int Kinds => (Columns.Count > 0 ? 1 : 0) + (Beams.Count > 0 ? 1 : 0) + (Slabs.Count > 0 ? 1 : 0);
        }
    }
}
