using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Cad.AutoCAD.Grids;
using TPArch.Core.Grids;
using TPArch.Core.Persistence;
using TPArch.Core.Project;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Module.Project.Services
{
    /// <summary>
    /// Đọc / ghi bộ dữ liệu chung (spec <c>docs/specs/project/project-share.md</c>): CHỈ ĐỌC file khác (tab đang mở, xref đang gắn, file đã lấy bộ trên ổ đĩa — câu 5); chỉ ghi bản vẽ
    /// đang chạy lệnh. Mọi lỗi (file hỏng, thiếu, đang khóa, Google Drive chưa tải, dữ liệu của bản tool mới hơn) → bỏ qua file / mục đó + ghi log, không bao giờ ném ra ngoài
    /// (mục BẮT BUỘC của spec).
    /// </summary>
    internal static class ProjectShareStore
    {
        private static readonly Regex TypeIdPattern = new Regex("\"typeId\":\"([^\"]+)\"", RegexOptions.Compiled);

        /// <summary>File trên ổ đĩa đã đọc (đường dẫn → giờ sửa file + bộ) — không đọc lại file chưa đổi.</summary>
        private static readonly Dictionary<string, (DateTime Written, ShareFile? File)> DiskCache = new Dictionary<string, (DateTime, ShareFile?)>(StringComparer.OrdinalIgnoreCase);

        /// <summary>Giờ sửa từng mục của bản vẽ đang mở, theo dõi trong phiên (<see cref="ProjectShareRules.Clock"/>).</summary>
        private static readonly Dictionary<Document, List<ShareSection>> Seen = new Dictionary<Document, List<ShareSection>>();

        /// <summary>Bộ + bản ghi của một bản vẽ. <paramref name="changedUtc"/> = giờ của thay đổi chưa ghi dấu.</summary>
        public static ShareFile Read(Transaction tr, Database db, string path, DateTime changedUtc)
        {
            var records = new Dictionary<string, DataEnvelope>(StringComparer.Ordinal);
            foreach (string key in ProjectShareRules.RecordKeys)
            {
                try
                {
                    if (EnvelopeStore.ReadNamed(tr, db, key) is DataEnvelope envelope)
                    {
                        records[key] = envelope;
                    }
                }
                catch (System.Exception ex)
                {
                    ProjectRuntime.Logger?.Warn($"Bộ dữ liệu chung: không đọc được {key} — bỏ qua. {ex.Message}");
                }
            }

            return new ShareFile(Name(path), path, ReadShare(tr, db), records, changedUtc);
        }

        public static ProjectShare? ReadShare(Transaction tr, Database db)
        {
            try
            {
                DataEnvelope? envelope = EnvelopeStore.ReadNamed(tr, db, ProjectShareStorage.Key);
                if (envelope is null || envelope.Type != ProjectShareStorage.DataType)
                {
                    return null;
                }

                ProjectShare share = ProjectShareStorage.Serializer.Unwrap(envelope);
                return share.Id.Length > 0 ? share : null;
            }
            catch (System.Exception ex)
            {
                ProjectRuntime.Logger?.Warn("Bộ dữ liệu chung hỏng / của bản TP-Arch mới hơn — coi như chưa có bộ. " + ex.Message);
                return null;
            }
        }

        public static string Name(string path)
        {
            try
            {
                return string.IsNullOrEmpty(path) ? "Bản vẽ chưa lưu" : Path.GetFileName(path);
            }
            catch (System.Exception)
            {
                return path ?? string.Empty;
            }
        }

        /// <summary>Đường dẫn của bản vẽ đang mở (chưa lưu → rỗng).</summary>
        public static string PathOf(Document doc)
        {
            try
            {
                string name = doc.IsNamedDrawing ? doc.Name ?? string.Empty : string.Empty; // chưa lưu: tên tạm; Database.Filename sau lưu tự động là file .sv$ trong Temp
                return name.Length > 0 && File.Exists(name) ? name : string.Empty;
            }
            catch (System.Exception)
            {
                return string.Empty;
            }
        }

        /// <summary>
        /// Giờ của thay đổi chưa ghi dấu khi lần đầu xem bản vẽ: giờ lưu gần nhất (chưa lưu lần nào → bây giờ). Sửa trong phiên lấy giờ theo dõi (<see cref="ReadTracked"/>) — KHÔNG
        /// dùng "bản vẽ đang có sửa" (mọi thao tác vẽ đều làm bản vẽ có sửa → file đang xem luôn thắng, không nhận được cập nhật từ file kia — lỗi 03/12).
        /// </summary>
        public static DateTime ChangedOf(Document doc)
        {
            try
            {
                string path = PathOf(doc);
                return path.Length == 0 ? DateTime.UtcNow : File.GetLastWriteTimeUtc(path);
            }
            catch (System.Exception)
            {
                return DateTime.UtcNow;
            }
        }

        public static ShareFile ReadDocument(Document doc) => doc.ReadOnly(tr => Read(tr, doc.Database, PathOf(doc), ChangedOf(doc)));

        /// <summary>Bản vẽ đang mở kèm giờ sửa từng mục theo dõi trong phiên (sửa vừa thấy = bây giờ).</summary>
        public static ShareFile ReadTracked(Document doc)
        {
            ShareFile file = ReadDocument(doc);
            Seen.TryGetValue(doc, out List<ShareSection>? seen);
            List<ShareSection> sections = ProjectShareRules.Clock(file, seen, DateTime.UtcNow);
            Seen[doc] = sections;
            return ProjectShareRules.WithSections(file, sections);
        }

        /// <summary>Quên giờ theo dõi (bản vẽ đóng, hoặc vừa ghi dấu — lần xem sau đọc dấu đã ghi).</summary>
        public static void Forget(Document doc) => Seen.Remove(doc);

        /// <summary>Các file đang mở khác (tab bên cạnh) — chỉ đọc.</summary>
        public static List<ShareFile> OpenDocuments(Document self)
        {
            var result = new List<ShareFile>();
            foreach (Document doc in AcApp.DocumentManager)
            {
                if (ReferenceEquals(doc, self) || doc.IsDisposed)
                {
                    continue;
                }

                try
                {
                    result.Add(ReadTracked(doc));
                }
                catch (System.Exception ex)
                {
                    ProjectRuntime.Logger?.Warn("Bộ dữ liệu chung: không đọc được tab " + doc.Name + " — " + ex.Message);
                }
            }

            return result;
        }

        /// <summary>Xref đang gắn trong bản vẽ (AutoCAD đã nạp sẵn) — chỉ đọc.</summary>
        public static List<ShareFile> LoadedXrefs(Document doc)
        {
            var result = new List<ShareFile>();
            try
            {
                Database db = doc.Database;
                doc.ReadOnly(tr =>
                {
                    foreach (ObjectId id in (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead))
                    {
                        try
                        {
                            if (!(tr.GetObject(id, OpenMode.ForRead) is BlockTableRecord record) || !record.IsFromExternalReference || !record.IsResolved)
                            {
                                continue;
                            }

                            Database? xdb = record.GetXrefDatabase(false);
                            if (xdb is null)
                            {
                                continue;
                            }

                            string path = XrefFiles.Locate(record, db);
                            using (Transaction xtr = xdb.TransactionManager.StartOpenCloseTransaction())
                            {
                                DateTime changed = File.Exists(path) ? File.GetLastWriteTimeUtc(path) : DateTime.MinValue;
                                result.Add(Read(xtr, xdb, path, changed));
                                xtr.Commit();
                            }
                        }
                        catch (System.Exception ex)
                        {
                            ProjectRuntime.Logger?.Warn("Bộ dữ liệu chung: bỏ qua một xref — " + ex.Message);
                        }
                    }

                    return 0;
                });
            }
            catch (System.Exception ex)
            {
                ProjectRuntime.Logger?.Warn("Bộ dữ liệu chung: không đọc được xref — " + ex.Message);
            }

            return result;
        }

        /// <summary>
        /// File đã lấy bộ + file chính trên ổ đĩa (đường dẫn tương đối — câu 5): chỉ đọc, bỏ qua file đã có trong <paramref name="known"/>, file không có, file đám mây chưa tải về.
        /// </summary>
        public static List<ShareFile> DiskSources(ShareFile self, IEnumerable<string> known)
        {
            var result = new List<ShareFile>();
            if (self.Share is null || self.Path.Length == 0)
            {
                return result;
            }

            var skip = new HashSet<string>(known.Where(k => !string.IsNullOrEmpty(k)).Select(Full), StringComparer.OrdinalIgnoreCase) { Full(self.Path) };
            foreach (string relative in self.Share.Sources.Concat(new[] { self.Share.MainPath }).Where(r => !string.IsNullOrWhiteSpace(r)).Distinct(StringComparer.OrdinalIgnoreCase))
            {
                string path = ProjectShareRules.Resolve(self.Path, relative);
                if (path.Length == 0 || !skip.Add(Full(path)))
                {
                    continue;
                }

                if (ReadDisk(path) is ShareFile file)
                {
                    result.Add(file);
                }
            }

            return result;
        }

        private static string Full(string path)
        {
            try
            {
                return Path.GetFullPath(path);
            }
            catch (System.Exception)
            {
                return path;
            }
        }

        private static ShareFile? ReadDisk(string path)
        {
            try
            {
                var info = new FileInfo(path);
                if (!info.Exists)
                {
                    return null;
                }

                // File đám mây chưa tải về (Google Drive / OneDrive): đọc sẽ làm treo chờ tải → bỏ qua (mục BẮT BUỘC: không chặn AutoCAD).
                const FileAttributes recallOnDataAccess = (FileAttributes)0x00400000;
                if ((info.Attributes & (FileAttributes.Offline | recallOnDataAccess)) != 0)
                {
                    return null;
                }

                DateTime written = info.LastWriteTimeUtc;
                if (DiskCache.TryGetValue(path, out (DateTime Written, ShareFile? File) cached) && cached.Written == written)
                {
                    return cached.File;
                }

                ShareFile? file = null;
                using (var db = new Database(false, true))
                {
                    db.ReadDwgFile(path, FileOpenMode.OpenForReadAndAllShare, true, string.Empty);
                    db.CloseInput(true);
                    using (Transaction tr = db.TransactionManager.StartOpenCloseTransaction())
                    {
                        file = Read(tr, db, path, written);
                        tr.Commit();
                    }
                }

                DiskCache[path] = (written, file);
                return file;
            }
            catch (System.Exception ex)
            {
                ProjectRuntime.Logger?.Warn("Bộ dữ liệu chung: không đọc được \"" + path + "\" — bỏ qua. " + ex.Message);
                return null;
            }
        }

        /// <summary>Mã kiểu đang có đối tượng dùng trong bản vẽ (tường, cửa trong tường, cột, dầm, sàn — kể cả trong block tầng).</summary>
        public static HashSet<string> UsedTypes(Document doc)
        {
            var used = new HashSet<string>(StringComparer.Ordinal);
            try
            {
                Database db = doc.Database;
                doc.ReadOnly(tr =>
                {
                    foreach (ObjectId id in GroupBlockSpaces.ModelEntities(tr, db))
                    {
                        try
                        {
                            if (id.IsErased || !(tr.GetObject(id, OpenMode.ForRead) is Entity entity) || entity.ExtensionDictionary.IsNull
                                || !(EnvelopeStore.Read(tr, entity) is DataEnvelope envelope))
                            {
                                continue;
                            }

                            foreach (Match match in TypeIdPattern.Matches(envelope.Payload))
                            {
                                used.Add(match.Groups[1].Value);
                            }
                        }
                        catch (System.Exception)
                        {
                            // Đối tượng hỏng: bỏ qua.
                        }
                    }

                    return 0;
                });
            }
            catch (System.Exception ex)
            {
                ProjectRuntime.Logger?.Warn("Bộ dữ liệu chung: không đọc được kiểu đang dùng — " + ex.Message);
            }

            return used;
        }

        /// <summary>
        /// So bộ của bản vẽ <paramref name="doc"/> với tab đang mở + xref đang gắn + file đã lấy bộ. Chỉ đọc. Kiểu đang dùng chỉ quét khi có mục kiểu khác nhau (nhẹ — mục 33).
        /// </summary>
        public static (ShareFile Self, List<ShareFile> Open, SharePlan Plan) Evaluate(Document doc)
        {
            ShareFile self = ReadTracked(doc);
            List<ShareFile> open = OpenDocuments(doc);
            if (self.Share is null)
            {
                var alone = new SharePlan();
                if (DrawnGrid(doc, self) is ShareTake drawn)
                {
                    alone.Pending.Add(drawn);
                }

                return (self, open, alone);
            }

            var others = new List<ShareFile>(open);
            others.AddRange(LoadedXrefs(doc));
            others.AddRange(DiskSources(self, others.Select(o => o.Path)));
            SharePlan plan = ProjectShareRules.Plan(self, others, null);
            if (plan.Quiet.Concat(plan.Pending).Any(t => ProjectShareRules.IsTypeSection(t.Section)))
            {
                plan = ProjectShareRules.Plan(self, others, UsedTypes(doc));
            }

            if (DrawnGrid(doc, self) is ShareTake grid)
            {
                // Lưới đã vẽ trong chính bản vẽ này là việc của người dùng — ưu tiên hơn lưới của file khác.
                plan.Pending.RemoveAll(x => x.Section == ProjectShareRules.Grid);
                plan.Quiet.RemoveAll(x => x.Section == ProjectShareRules.Grid);
                plan.Pending.Add(grid);
            }

            return (self, open, plan);
        }

        /// <summary>
        /// Lưới trục ĐÃ VẼ trong bản vẽ mà thông tin lưới của tool còn trống (lưới mặc định — vd. bị lưới chưa thiết lập của file khác chép đè trước bản sửa 03/12): đề xuất nhận
        /// lưới đã vẽ làm thông tin lưới (bấm mới ghi; chỉ ghi thông số, không vẽ lại). Không có lưới đã vẽ → null.
        /// </summary>
        public static ShareTake? DrawnGrid(Document doc, ShareFile self)
        {
            try
            {
                if (ProjectShareRules.Part(self.Records, ProjectShareRules.Grid) != null)
                {
                    return null;
                }

                Database db = doc.Database;
                GridSystem? drawn = doc.ReadOnly(tr => GridReader.InModel(tr, db).Select(g => g.Grid.System).Where(s => !XrefGrid.IsEmpty(s))
                    .OrderByDescending(s => s.Axes.Count).FirstOrDefault());
                if (drawn is null)
                {
                    return null;
                }

                ProjectModel project = ProjectShareRules.Project(self.Records)?.Clone() ?? new ProjectModel();
                project.Grid = drawn.Clone();
                var records = new Dictionary<string, DataEnvelope>(StringComparer.Ordinal) { [ProjectStorage.Key] = ProjectStorage.Serializer.Wrap(project) };
                var from = new ShareFile(self.Name, self.Path, self.Share, records, DateTime.UtcNow);
                string hash = ProjectShareRules.Hashes(records).TryGetValue(ProjectShareRules.Grid, out string? h) ? h : string.Empty;
                string names = string.Join(", ", drawn.Axes.Select(a => a.Name).Take(10));
                return new ShareTake(ProjectShareRules.Grid, from, hash, DateTime.UtcNow.Ticks,
                    new[] { $"Lưới trục: nhận lưới đã vẽ trong bản vẽ ({drawn.Axes.Count} trục: {names})" });
            }
            catch (System.Exception ex)
            {
                ProjectRuntime.Logger?.Warn("Bộ dữ liệu chung: không đọc được lưới đã vẽ — " + ex.Message);
                return null;
            }
        }

        /// <summary>Bộ của file ở <paramref name="selfPath"/> khi nhận bộ của <paramref name="source"/>: cùng mã, file chính + file nguồn theo đường dẫn tương đối.</summary>
        public static ProjectShare JoinFrom(string selfPath, ShareFile source)
        {
            string mainFull = source.Share!.MainPath.Length > 0 ? ProjectShareRules.Resolve(source.Path, source.Share.MainPath) : source.Path;
            return ProjectShareRules.Join(source, ProjectShareRules.Relative(selfPath, mainFull), ProjectShareRules.Relative(selfPath, source.Path));
        }

        /// <summary>
        /// Chuẩn hóa xref (DS6): tab xref vừa mở nhận bộ của file tổng — file tổng chưa có bộ thì lập (chỉ dữ liệu, không đổi bản vẽ). Xref chỉ nhận mục CHƯA CÓ (+ kiểu gộp theo mã);
        /// mục xref đã có giữ nguyên — khác file tổng thì icon Đồng bộ báo ở bên cũ hơn (người dùng 03/12: không chép đè). Xref đã có bộ → giữ. Lỗi → ghi log, tab vẫn mở.
        /// </summary>
        public static void JoinXref(Document master, Document xref)
        {
            try
            {
                ShareFile main = ReadDocument(master);
                if (main.Share is null)
                {
                    using (master.LockDocument())
                    {
                        Database mdb = master.Database;
                        mdb.Run(tr => EnvelopeStore.WriteNamed(tr, mdb, ProjectShareStorage.Key,
                            ProjectShareStorage.Serializer.Wrap(ProjectShareRules.Create(main.Name, main.Records, DateTime.UtcNow))));
                    }

                    main = ReadDocument(master);
                }

                ShareFile self = ReadDocument(xref);
                if (main.Share is null || self.Share != null)
                {
                    return;
                }

                List<ShareTake> takes = ProjectShareRules.JoinTakes(self, main);
                ProjectShare joined = JoinFrom(self.Path, main);
                using (xref.LockDocument())
                {
                    Database xdb = xref.Database;
                    xdb.Run(tr => Write(tr, xdb, self, takes, joined, self.ChangedUtc));
                }

                Forget(xref);
            }
            catch (System.Exception ex)
            {
                ProjectRuntime.Logger?.Error("Không gán được bộ dữ liệu dự án cho xref đang chuẩn hóa.", ex);
            }
        }

        /// <summary>
        /// Ghi các mục lấy về vào bản vẽ (trong giao dịch của lệnh) + đóng dấu bộ. CHỈ ghi thông số (bản ghi NOD) — không vẽ lại, không đổi tên block (người dùng 03/12: "tuyệt đối
        /// không được vẽ lại bất cứ thứ gì"). <paramref name="share"/> = bộ của file sau khi ghi (null = giữ bộ đang có; file chưa có bộ → không đóng dấu); mục khác bên kia mà không lấy
        /// mang giờ <paramref name="changedUtc"/>. Trả tên mục đã ghi.
        /// </summary>
        public static List<string> Write(Transaction tr, Database db, ShareFile self, IReadOnlyList<ShareTake> takes, ProjectShare? share, DateTime changedUtc)
        {
            var written = new List<string>();
            (Dictionary<string, DataEnvelope> records, ProjectModel? project) = ProjectShareRules.Merge(self.Records, takes);
            foreach (KeyValuePair<string, DataEnvelope> record in records)
            {
                EnvelopeStore.WriteNamed(tr, db, record.Key, record.Value);
            }

            if (project != null)
            {
                ProjectService.WriteData(tr, db, project); // mã dự án đổi: chỉ nhớ mã cũ (block cũ vẫn nhận ra), không đổi tên block
            }

            written.AddRange(takes.Select(t => ProjectShareRules.Title(t.Section)).Distinct());
            if ((share ?? self.Share) is ProjectShare current)
            {
                ShareFile after = Read(tr, db, self.Path, changedUtc);
                ProjectShare stamped = ProjectShareRules.Stamp(current, after.Records, takes, changedUtc);
                EnvelopeStore.WriteNamed(tr, db, ProjectShareStorage.Key, ProjectShareStorage.Serializer.Wrap(stamped));
            }

            return written;
        }
    }
}
