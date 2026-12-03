using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Cad.AutoCAD;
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
                string name = doc.IsNamedDrawing ? doc.Database.Filename ?? string.Empty : string.Empty; // chưa lưu: Filename là file mẫu .dwt
                return name.Length > 0 && File.Exists(name) ? name : string.Empty;
            }
            catch (System.Exception)
            {
                return string.Empty;
            }
        }

        /// <summary>Giờ thay đổi chưa ghi dấu của bản vẽ đang mở: đang có sửa chưa lưu (bản vẽ hiện hành) hoặc chưa lưu lần nào → bây giờ; còn lại → giờ lưu gần nhất.</summary>
        public static DateTime ChangedOf(Document doc)
        {
            try
            {
                if (ReferenceEquals(doc, AcApp.DocumentManager.MdiActiveDocument) && Convert.ToInt32(AcApp.GetSystemVariable("DBMOD"), System.Globalization.CultureInfo.InvariantCulture) != 0)
                {
                    return DateTime.UtcNow;
                }

                string path = PathOf(doc);
                return path.Length == 0 ? DateTime.UtcNow : File.GetLastWriteTimeUtc(path);
            }
            catch (System.Exception)
            {
                return DateTime.UtcNow;
            }
        }

        public static ShareFile ReadDocument(Document doc) => doc.ReadOnly(tr => Read(tr, doc.Database, PathOf(doc), ChangedOf(doc)));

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
                    result.Add(ReadDocument(doc));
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

                            string path = XrefNormalize.Resolve(record.PathName ?? string.Empty, db.Filename);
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
            ShareFile self = ReadDocument(doc);
            List<ShareFile> open = OpenDocuments(doc);
            if (self.Share is null)
            {
                return (self, open, new SharePlan());
            }

            var others = new List<ShareFile>(open);
            others.AddRange(LoadedXrefs(doc));
            others.AddRange(DiskSources(self, others.Select(o => o.Path)));
            SharePlan plan = ProjectShareRules.Plan(self, others, null);
            if (plan.Quiet.Concat(plan.Pending).Any(t => ProjectShareRules.IsTypeSection(t.Section)))
            {
                plan = ProjectShareRules.Plan(self, others, UsedTypes(doc));
            }

            return (self, open, plan);
        }

        /// <summary>Mọi mục của <paramref name="source"/> khác <paramref name="self"/> (nhận nguyên bộ — câu 4).</summary>
        public static List<ShareTake> AllFrom(ShareFile self, ShareFile source)
        {
            var takes = new List<ShareTake>();
            Dictionary<string, string> mine = ProjectShareRules.Hashes(self.Records);
            foreach (KeyValuePair<string, string> section in ProjectShareRules.Hashes(source.Records))
            {
                if (!mine.TryGetValue(section.Key, out string? hash) || hash != section.Value)
                {
                    takes.Add(new ShareTake(section.Key, source, section.Value, ProjectShareRules.Modified(source, section.Key, section.Value),
                        ProjectShareRules.Describe(section.Key, self.Records, source.Records, null).Lines));
                }
            }

            return takes;
        }

        /// <summary>Bộ của file ở <paramref name="selfPath"/> khi nhận bộ của <paramref name="source"/>: cùng mã, file chính + file nguồn theo đường dẫn tương đối.</summary>
        public static ProjectShare JoinFrom(string selfPath, ShareFile source)
        {
            string mainFull = source.Share!.MainPath.Length > 0 ? ProjectShareRules.Resolve(source.Path, source.Share.MainPath) : source.Path;
            return ProjectShareRules.Join(source, ProjectShareRules.Relative(selfPath, mainFull), ProjectShareRules.Relative(selfPath, source.Path));
        }

        /// <summary>
        /// Chuẩn hóa xref (DS6): tab xref vừa mở nhận bộ của file tổng — file tổng chưa có bộ thì lập (chỉ dữ liệu, không đổi bản vẽ). Xref đã có bộ KHÁC → giữ (người dùng tự đổi bằng
        /// icon). Lỗi → ghi log, tab vẫn mở bình thường.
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

                List<ShareTake> takes = AllFrom(self, main);
                ProjectShare joined = JoinFrom(self.Path, main);
                using (xref.LockDocument())
                {
                    Database xdb = xref.Database;
                    xdb.Run(tr => Write(tr, xdb, self, takes, joined));
                }
            }
            catch (System.Exception ex)
            {
                ProjectRuntime.Logger?.Error("Không gán được bộ dữ liệu dự án cho xref đang chuẩn hóa.", ex);
            }
        }

        /// <summary>
        /// Ghi các mục lấy về vào bản vẽ (trong giao dịch của lệnh) + đóng dấu bộ. <paramref name="share"/> = bộ của file sau khi ghi (null = giữ bộ đang có). Trả tên mục đã ghi.
        /// </summary>
        public static List<string> Write(Transaction tr, Database db, ShareFile self, IReadOnlyList<ShareTake> takes, ProjectShare? share)
        {
            var written = new List<string>();
            (Dictionary<string, DataEnvelope> records, ProjectModel? project) = ProjectShareRules.Merge(self.Records, takes);
            foreach (KeyValuePair<string, DataEnvelope> record in records)
            {
                EnvelopeStore.WriteNamed(tr, db, record.Key, record.Value);
            }

            if (project != null)
            {
                ProjectService.Write(tr, db, project); // mã dự án đổi → block tool đổi tên theo (đã có)
            }

            written.AddRange(takes.Select(t => ProjectShareRules.Title(t.Section)).Distinct());
            ShareFile after = Read(tr, db, self.Path, DateTime.UtcNow);
            ProjectShare stamped = ProjectShareRules.Stamp(share ?? self.Share ?? throw new InvalidOperationException("Bản vẽ chưa có bộ dữ liệu."), after.Records, takes, DateTime.UtcNow);
            EnvelopeStore.WriteNamed(tr, db, ProjectShareStorage.Key, ProjectShareStorage.Serializer.Wrap(stamped));
            return written;
        }
    }
}
