using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
using TPArch.Core.Persistence;
using TPArch.Core.Project;
using TPArch.Core.Settings;
using TPArch.Module.Project.Services;
using TPArch.Module.Project.ViewModels;
using TPArch.Module.Project.Views;
using TPArch.UI.Feedback;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Module.Project.Commands
{
    /// <summary>Template tab Dự án vừa bấm (dòng danh sách / dòng "Trước lần nạp") — lệnh nạp / xuất lấy một lần.</summary>
    internal sealed class TemplateRequest
    {
        public TemplateRequest(string name, string path, bool backup = false)
        {
            Name = name;
            Path = path;
            Backup = backup;
        }

        public string Name { get; }

        public string Path { get; }

        /// <summary>Bản sao lưu tool tự ghi trước lần nạp gần nhất → khôi phục ĐÚNG như lúc đó (không gộp).</summary>
        public bool Backup { get; }
    }

    /// <summary>
    /// Template dự án (V5 07/12, spec docs/specs/ui/free-drawing.md câu 5 + V5-1 → V5-4; trước là "Hồ sơ dự án" 27/10 — cùng định dạng file .tpaproj, lệnh giữ tên):
    /// <c>TPA_TEMPLATE_SAVE</c> lưu thiết lập của bản vẽ thành một template TRÊN MÁY (%AppData%\TPArch\Templates — bản vẽ nào cũng thấy); <c>TPA_PROJECT_IMPORT</c> nạp
    /// template vừa bấm trên tab (gõ lệnh / icon Nhập → chọn file .tpaproj, file được thêm vào danh sách) qua bảng TICK NHÓM — nhóm tick lấy theo template, nhóm bỏ tick giữ
    /// của bản vẽ; <c>TPA_PROJECT_RESET</c> (Gốc) = cùng bảng với thiết lập gốc của tool; <c>TPA_PROJECT_EXPORT</c> xuất một template ra file để mang sang máy khác.
    /// Không bao giờ đụng thông tin dự án, lưới, hình đã vẽ (người dùng bấm ⟳ khi muốn vẽ lại). Luôn tự sao lưu trước khi ghi (%AppData%\TPArch\Backups — dòng "Trước lần
    /// nạp" trên tab). Luật chọn nhóm / gộp ở Core <see cref="ProjectTemplates"/>.
    /// </summary>
    public sealed partial class ProjectCommands
    {
        /// <summary>Thư viện cửa kiểu cũ (<c>DoorLibrary/</c> trong hồ sơ) vẫn ở <c>%AppData%TPArch</c> cho bước chuyển cũ của thư viện cửa đọc (ADR-0031).</summary>
        private static string LegacyRoot => TpaFolder.LocalFolder;

        /// <summary>Template tab vừa bấm — lệnh nạp / xuất lấy một lần (gõ lệnh trần → hộp chọn file / template của bản vẽ đang mở).</summary>
        internal static TemplateRequest? PendingTemplateRequest { get; set; }

        [CommandMethod(ProjectCommandNames.TemplateSave)]
        public void SaveTemplate()
        {
            Run("lưu template", (doc, ed, service) =>
            {
                string suggestion = TemplateName(ProjectPackages.SuggestFileName(service.GetCurrent().Info.Name, doc.Name));
                var ask = new PromptStringOptions($"\nTên template <{suggestion}>: ") { AllowSpaces = true };
                PromptResult typed = ed.GetString(ask);
                if (typed.Status != PromptStatus.OK)
                {
                    return;
                }

                string name = TemplateName(string.IsNullOrWhiteSpace(typed.StringResult) ? suggestion : typed.StringResult);
                bool replace = ProjectTemplateLibrary.Find(name) != null;
                ProjectPackage package = BuildTemplate(doc, service);
                ProjectTemplateLibrary.Save(name, package);
                ed.WriteMessage($"\nTP-Arch: đã lưu template \"{name}\"{(replace ? " (thay template cùng tên)" : string.Empty)} — "
                    + $"{ProjectTemplates.Describe(package).Count} nhóm, {package.Files.Count} file thư viện.");
                Toasts.Success($"Đã lưu template \"{name}\"");
            });
        }

        [CommandMethod(ProjectCommandNames.PackageExport)]
        public void ExportPackage()
        {
            Run("xuất template", (doc, ed, service) =>
            {
                TemplateRequest? request = PendingTemplateRequest;
                PendingTemplateRequest = null;
                string folder = PackageFolder(doc);
                string suggested = request != null ? ProjectTemplates.FileName(request.Name) : ProjectPackages.SuggestFileName(service.GetCurrent().Info.Name, doc.Name);
                var options = new PromptSaveFileOptions("\nXuất template")
                {
                    Filter = ProjectPackages.FileFilter,
                    DialogCaption = "Xuất template dự án",
                    InitialDirectory = folder,
                    InitialFileName = Path.Combine(folder, suggested),
                };
                PromptFileNameResult picked = ed.GetFileNameForSave(options);
                if (picked.Status != PromptStatus.OK)
                {
                    return;
                }

                string path = picked.StringResult.EndsWith(ProjectPackages.Extension, StringComparison.OrdinalIgnoreCase)
                    ? picked.StringResult
                    : picked.StringResult + ProjectPackages.Extension;
                if (request != null)
                {
                    if (!string.Equals(Path.GetFullPath(request.Path), Path.GetFullPath(path), StringComparison.OrdinalIgnoreCase))
                    {
                        File.Copy(request.Path, path, overwrite: true); // hộp lưu file đã hỏi ghi đè
                    }
                }
                else
                {
                    ProjectTemplateLibrary.Write(path, BuildTemplate(doc, service)); // gõ lệnh: template của bản vẽ đang mở
                }

                RememberFolder(path);
                ed.WriteMessage($"\nTP-Arch: đã xuất {path}");
                Toasts.Success("Đã xuất template " + Path.GetFileName(path));
            });
        }

        [CommandMethod(ProjectCommandNames.PackageImport)]
        public void ImportPackage()
        {
            Run("nạp template", (doc, ed, service) =>
            {
                TemplateRequest? request = PendingTemplateRequest;
                PendingTemplateRequest = null;
                if (request is null)
                {
                    request = PickTemplateFile(doc, ed);
                    if (request is null)
                    {
                        return;
                    }
                }

                ProjectPackage package;
                try
                {
                    package = ProjectTemplateLibrary.Read(request.Path);
                }
                catch (InvalidDataException ex)
                {
                    ed.WriteMessage("\nTP-Arch: " + ex.Message);
                    Toasts.Warning(ex.Message);
                    return;
                }

                if (request.Backup && string.Equals(package.Drawing, Path.GetFileName(doc.Name), StringComparison.OrdinalIgnoreCase))
                {
                    LoadGroups(doc, ed, service, package, "Khôi phục trước lần nạp", "Khôi phục", "Về đúng thiết lập lúc đó", exact: true, "Đã khôi phục");
                }
                else if (request.Backup)
                {
                    // Bản sao lưu của BẢN VẼ KHÁC: không "về đúng lúc đó" (sẽ xóa kiểu / tầng của bản vẽ này) — nạp như một template thường.
                    string from = package.Drawing.Length > 0 ? package.Drawing : request.Name;
                    LoadGroups(doc, ed, service, package, $"Nạp bản sao lưu của {from}", "Nạp", "Của bản vẽ khác — nhóm bỏ tick giữ nguyên", exact: false,
                        $"Đã nạp bản sao lưu của {from}", remember: false);
                }
                else
                {
                    LoadGroups(doc, ed, service, package, $"Nạp template \"{request.Name}\"", "Nạp", "Nhóm bỏ tick giữ của bản vẽ", exact: false,
                        $"Đã nạp template \"{request.Name}\"");
                }
            });
        }

        [CommandMethod(ProjectCommandNames.ResetDefaults)]
        public void ResetDefaults()
        {
            Run("khôi phục thiết lập gốc", (doc, ed, service) =>
            {
                ProjectSettings defaults = ProjectRuntime.Settings?.GetDefaults() ?? new ProjectSettings();
                LoadGroups(doc, ed, service, ProjectTemplates.Defaults(defaults), "Thiết lập gốc của tool", "Về gốc", "Nhóm bỏ tick giữ của bản vẽ", exact: false,
                    "Đã về thiết lập gốc");
            });
        }

        /// <summary>
        /// Bảng tick nhóm → ghi các bản ghi ĐỔI trong một giao dịch (một bước UNDO) + thêm thư viện còn thiếu trên máy. Không vẽ lại gì: hình đã vẽ đổi khi người dùng bấm ⟳.
        /// </summary>
        private static void LoadGroups(Document doc, Editor ed, ProjectService service, ProjectPackage package, string title, string okText, string hint, bool exact, string done,
            bool remember = true)
        {
            List<TemplateGroupInfo> groups = ProjectTemplates.Describe(package, exact);
            if (groups.Count == 0)
            {
                ed.WriteMessage("\nTP-Arch: file không có nhóm thiết lập nào để nạp.");
                Toasts.Warning("File không có nhóm thiết lập nào để nạp");
                return;
            }

            var dialog = new TemplateGroupsDialog(new TemplateGroupsViewModel(title, okText, hint, groups, remember: remember && !exact));
            if (AcApp.ShowModalWindow(dialog) != true || dialog.Result is null)
            {
                return;
            }

            List<string> ticked = dialog.Result.ToList();
            ProjectSettings settings = ProjectRuntime.Settings?.GetCurrent() ?? new ProjectSettings();
            ProjectModel project = service.GetCurrent();
            Database db = doc.Database;
            Dictionary<string, DataEnvelope> records = ReadTemplateRecords(db);
            Dictionary<string, DataEnvelope> changes = ProjectTemplates.Apply(settings, project, records, package, ticked, exact);
            string backup = string.Empty;
            if (changes.Count > 0)
            {
                backup = SaveBackup(doc, service, settings, project);
                bool shared = false;
                if (changes.TryGetValue(SettingsStorage.DictionaryKey, out DataEnvelope? standards) && ProjectRuntime.Settings != null)
                {
                    // Tiêu chuẩn là bộ CHUNG trong thư mục TP Arch (ADR-0031): ghi đè bộ đang dùng, không ghi vào bản vẽ; layer / chữ dim của bản vẽ đổi ở lệnh đồng bộ theo sau.
                    ProjectRuntime.Settings.SaveShared(SettingsStorage.Serializer.Unwrap(standards));
                    shared = true;
                }

                db.Run(tr =>
                {
                    foreach (KeyValuePair<string, DataEnvelope> change in changes)
                    {
                        if (!(shared && change.Key == SettingsStorage.DictionaryKey))
                        {
                            EnvelopeStore.WriteNamed(tr, db, change.Key, change.Value);
                        }
                    }
                });

                if (service.Pending != null && changes.TryGetValue(ProjectStorage.Key, out DataEnvelope? stored))
                {
                    // Tab Dự án đang gõ dở thông tin: giữ phần đang gõ, chỉ nhận Bảng cao độ mới (như bảng tầng).
                    ProjectModel next = ProjectStorage.Serializer.Unwrap(stored);
                    service.Pending.Levels = next.Levels.Select(l => l.Clone()).ToList();
                    service.Pending.DefaultBeamDepth = next.DefaultBeamDepth;
                    service.Pending.CurrentLevelId = next.CurrentLevelId;
                }
            }

            int files = exact ? 0 : WriteLibrary(package, ticked);
            if (changes.Count == 0 && files == 0)
            {
                ed.WriteMessage("\nTP-Arch: bản vẽ đã đúng các nhóm vừa chọn — không có gì đổi.");
                Toasts.Info("Bản vẽ đã đúng các nhóm vừa chọn");
                return;
            }

            service.RaiseChanged();
            ProjectRuntime.Settings?.RaiseChanged();
            ProjectTemplateLibrary.RaiseChanged(); // dòng "Trước lần nạp" trên tab
            ed.WriteMessage($"\nTP-Arch: {char.ToLowerInvariant(done[0]) + done.Substring(1)} — {ProjectTemplates.Titles(ticked)}"
                + (files > 0 ? $"; thêm {files} file thư viện" : string.Empty) + "."
                + (backup.Length > 0 ? $"\n  Sao lưu: {backup}\n  Hình đã vẽ giữ nguyên — bấm ⟳ Cập nhật khi muốn vẽ lại theo thiết lập mới." : string.Empty));
            Toasts.Success(changes.Count > 0 ? done + " — bấm ⟳ để vẽ lại" : done);
        }

        /// <summary>Icon Nhập / gõ lệnh: chọn file .tpaproj → thêm vào danh sách template trên máy (trùng tên → "Tên (2)") → nạp luôn.</summary>
        private static TemplateRequest? PickTemplateFile(Document doc, Editor ed)
        {
            string folder = PackageFolder(doc);
            var options = new PromptOpenFileOptions("\nNhập template")
            {
                Filter = ProjectPackages.FileFilter,
                DialogCaption = "Nhập template dự án",
                InitialDirectory = folder,
            };
            if (NewestPackageIn(folder) is string newest)
            {
                options.InitialFileName = newest;
            }

            PromptFileNameResult picked = ed.GetFileNameForOpen(options);
            if (picked.Status != PromptStatus.OK)
            {
                return null;
            }

            RememberFolder(picked.StringResult);
            try
            {
                ProjectTemplateLibrary.Read(picked.StringResult); // không phải file TP-Arch → không thêm vào danh sách
            }
            catch (InvalidDataException ex)
            {
                ed.WriteMessage("\nTP-Arch: " + ex.Message);
                Toasts.Warning(ex.Message);
                return null;
            }

            string full = Path.GetFullPath(picked.StringResult);
            StoredTemplate? listed = ProjectTemplateLibrary.List().FirstOrDefault(t => string.Equals(Path.GetFullPath(t.Path), full, StringComparison.OrdinalIgnoreCase));
            if (listed != null)
            {
                return new TemplateRequest(listed.Name, listed.Path); // chọn đúng file đang nằm trong danh sách → không chép thêm
            }

            StoredTemplate added = ProjectTemplateLibrary.Import(picked.StringResult);
            ed.WriteMessage($"\nTP-Arch: đã thêm template \"{added.Name}\" vào danh sách.");
            return new TemplateRequest(added.Name, added.Path);
        }

        private static string RecentFolderPath => TpaFolder.SettingsFile(ProjectPackages.RecentFolderFile);

        /// <summary>Thư mục mở sẵn của hộp chọn file template: thư mục xuất / nhập lần trước → thư mục bản vẽ.</summary>
        private static string PackageFolder(Document doc)
        {
            string remembered = string.Empty;
            try
            {
                if (File.Exists(RecentFolderPath))
                {
                    remembered = File.ReadAllText(RecentFolderPath, Encoding.UTF8).Trim();
                }
            }
            catch (System.Exception ex)
            {
                ProjectRuntime.Logger?.Error("Không đọc được thư mục template gần nhất.", ex);
            }

            string drawing = Path.IsPathRooted(doc.Name) ? Path.GetDirectoryName(doc.Name) ?? string.Empty : string.Empty;
            return ProjectPackages.PickFolder(remembered, drawing, Directory.Exists);
        }

        /// <summary>Nhớ thư mục chứa file vừa xuất / nhập (lỗi ghi → bỏ qua, chỉ là tiện ích).</summary>
        private static void RememberFolder(string packagePath)
        {
            try
            {
                Directory.CreateDirectory(TpaFolder.SettingsFolder);
                File.WriteAllText(RecentFolderPath, Path.GetDirectoryName(packagePath) ?? string.Empty, new UTF8Encoding(false));
            }
            catch (System.Exception ex)
            {
                ProjectRuntime.Logger?.Error("Không ghi được thư mục template gần nhất.", ex);
            }
        }

        /// <summary>File .tpaproj mới nhất trong thư mục (chọn sẵn khi nhập) — đường dẫn đầy đủ hoặc null.</summary>
        private static string? NewestPackageIn(string folder)
        {
            if (folder.Length == 0 || !Directory.Exists(folder))
            {
                return null;
            }

            try
            {
                return ProjectPackages.NewestPackage(Directory.GetFiles(folder, "*" + ProjectPackages.Extension)
                    .Select(f => new KeyValuePair<string, DateTime>(f, File.GetLastWriteTimeUtc(f))));
            }
            catch (System.Exception ex)
            {
                ProjectRuntime.Logger?.Error("Không liệt kê được template trong thư mục.", ex);
                return null;
            }
        }

        /// <summary>Tên template từ chữ người dùng gõ / tên gợi ý (bỏ ký tự cấm, bỏ đuôi .tpaproj).</summary>
        private static string TemplateName(string? typed) => ProjectTemplates.UniqueName(typed, null);

        /// <summary>Template của bản vẽ đang mở: thiết lập ĐANG DÙNG theo nhóm + thư viện của các nhóm (Core <see cref="ProjectTemplates.Create"/>).</summary>
        private static ProjectPackage BuildTemplate(Document doc, ProjectService service) =>
            ProjectTemplates.Create(BuildPackage(doc, includeLibrary: true), ProjectRuntime.Settings?.GetCurrent() ?? new ProjectSettings(), service.GetCurrent());

        /// <summary>Các bản ghi thiết lập đang có trong bản vẽ (khóa của template); bản ghi đọc lỗi → coi như chưa có (ghi log).</summary>
        private static Dictionary<string, DataEnvelope> ReadTemplateRecords(Database db) =>
            db.Run(tr =>
            {
                var records = new Dictionary<string, DataEnvelope>(StringComparer.Ordinal);
                foreach (string key in ProjectTemplates.RecordKeys)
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
                        ProjectRuntime.Logger?.Error($"Bỏ qua bản ghi {key} khi nạp template.", ex);
                    }
                }

                return records;
            });

        /// <summary>Mọi bản ghi TP-Arch của bản vẽ (trừ bản ghi riêng từng file) + (tùy chọn) thư viện trên máy — nguyên liệu của template / bản sao lưu.</summary>
        private static ProjectPackage BuildPackage(Document doc, bool includeLibrary)
        {
            Database db = doc.Database;
            var package = new ProjectPackage
            {
                Created = DateTime.UtcNow.ToString("o", System.Globalization.CultureInfo.InvariantCulture),
                Tool = typeof(ProjectCommands).Assembly.GetName().Version?.ToString() ?? string.Empty,
                Drawing = Path.GetFileName(doc.Name),
            };
            db.Run(tr =>
            {
                var nod = (DBDictionary)tr.GetObject(db.NamedObjectsDictionaryId, OpenMode.ForRead);
                foreach (DBDictionaryEntry entry in nod)
                {
                    if (!ProjectPackages.IncludeKey(entry.Key))
                    {
                        continue;
                    }

                    try
                    {
                        if (EnvelopeStore.ReadNamed(tr, db, entry.Key) is DataEnvelope envelope)
                        {
                            package.Records.Add(PackageRecord.From(entry.Key, envelope));
                        }
                    }
                    catch (System.Exception ex)
                    {
                        ProjectRuntime.Logger?.Error($"Bỏ qua bản ghi {entry.Key} khi lưu template.", ex);
                    }
                }
            });

            if (includeLibrary)
            {
                // Đường dẫn trong hồ sơ giữ kiểu cũ (Symbols/…, Furniture/…, RoomDeploy/…) — file trên đĩa ở thư mục TP Arch (ADR-0031); DoorLibrary/ kiểu cũ ở %AppData%.
                foreach (KeyValuePair<string, string> entry in LibraryFiles())
                {
                    string relative = entry.Key;
                    string file = entry.Value;
                    if (ProjectTemplates.GroupOfFile(relative) is null)
                    {
                        continue; // thiết lập cá nhân (phím tắt, ui.json…), lưới đã lưu, template khác, bản sao lưu
                    }

                    try
                    {
                        if (new FileInfo(file).Length <= ProjectPackages.MaxFileBytes)
                        {
                            package.Files.Add(PackageFile.From(relative, File.ReadAllBytes(file)));
                        }
                    }
                    catch (IOException ex)
                    {
                        ProjectRuntime.Logger?.Error($"Bỏ qua file thư viện {relative} khi lưu template.", ex);
                    }
                }
            }

            return package;
        }

        /// <summary>File thư viện đưa được vào hồ sơ: (đường dẫn trong hồ sơ, file trên đĩa) — thư mục TP Arch + thư viện cửa kiểu cũ ở %AppData%\TPArch\DoorLibrary.</summary>
        private static IEnumerable<KeyValuePair<string, string>> LibraryFiles()
        {
            foreach (KeyValuePair<string, string> entry in TpaFolder.PackageFiles())
            {
                yield return entry;
            }

            string legacyDoors = Path.Combine(LegacyRoot, "DoorLibrary");
            if (Directory.Exists(legacyDoors))
            {
                foreach (string file in Directory.GetFiles(legacyDoors, "*", SearchOption.AllDirectories))
                {
                    yield return new KeyValuePair<string, string>(
                        file.Substring(LegacyRoot.Length).TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar).Replace('\\', '/'), file);
                }
            }
        }

        /// <summary>
        /// Thư viện của các nhóm tick → thư mục TP Arch (ADR-0031): CHỈ THÊM (V5-4) — file chưa có thì chép, file danh mục thì thêm mục chưa có, không bao giờ ghi đè. Trả về số file
        /// đã ghi.
        /// </summary>
        private static int WriteLibrary(ProjectPackage package, ICollection<string> groups)
        {
            int written = 0;
            foreach (PackageFile file in package.Files)
            {
                string? group = ProjectTemplates.GroupOfFile(file.Path);
                if (group is null || !groups.Contains(group))
                {
                    continue;
                }

                try
                {
                    string target = TpaFolder.PackageFile(file.Path)
                        ?? Path.Combine(LegacyRoot, ProjectPackages.Normalize(file.Path).Replace('/', Path.DirectorySeparatorChar));
                    byte[]? existing = File.Exists(target) ? File.ReadAllBytes(target) : null;
                    byte[]? content = ProjectTemplates.MergeLibraryFile(file.Path, existing, file.Bytes());
                    if (content is null)
                    {
                        continue;
                    }

                    Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                    File.WriteAllBytes(target, content);
                    written++;
                }
                catch (System.Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is FormatException)
                {
                    ProjectRuntime.Logger?.Error($"Không ghi được file thư viện {file.Path} của template.", ex);
                }
            }

            return written;
        }

        /// <summary>
        /// Sao lưu thiết lập ĐANG DÙNG của bản vẽ trước khi nạp / về gốc → đường dẫn file (%AppData%\TPArch\Backups). Cùng dạng template (kể cả Bảng cao độ trống) để dòng
        /// "Trước lần nạp" khôi phục đúng. Không kèm thư viện (nạp chỉ thêm, không ghi đè).
        /// </summary>
        private static string SaveBackup(Document doc, ProjectService service, ProjectSettings settings, ProjectModel project)
        {
            Directory.CreateDirectory(ProjectTemplateLibrary.BackupFolder);
            string name = TemplateName(ProjectPackages.SuggestFileName(service.GetCurrent().Info.Name, doc.Name));
            string path = Path.Combine(ProjectTemplateLibrary.BackupFolder, $"{name} {DateTime.Now:yyyy-MM-dd HHmmss}{ProjectPackages.Extension}");
            ProjectTemplateLibrary.Write(path, ProjectTemplates.Create(BuildPackage(doc, includeLibrary: false), settings, project, backup: true));
            return path;
        }
    }
}
