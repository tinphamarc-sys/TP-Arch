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
using TPArch.Module.Project.Services;

namespace TPArch.Module.Project.Commands
{
    /// <summary>
    /// Hồ sơ dự án TP-Arch (spec docs/specs/project/project-package.md, người dùng yêu cầu 27/10): Lưu (<c>TPA_PROJECT_EXPORT</c>) mọi bản ghi thiết lập
    /// của bản vẽ + thư viện cá nhân %AppData%\TPArch ra file <c>.tpaproj</c>; Nạp (<c>TPA_PROJECT_IMPORT</c>) ở máy khác → đủ thiết lập; Về mặc định
    /// (<c>TPA_PROJECT_RESET</c>) đưa ⚙ Tiêu chuẩn + kịch bản bản vẽ về mặc định. Nạp / Về mặc định luôn tự sao lưu trước vào %AppData%\TPArch\Backups.
    /// Quy tắc chọn bản ghi / file ở Core <see cref="ProjectPackages"/>.
    /// </summary>
    public sealed partial class ProjectCommands
    {
        private static string LibraryRoot => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "TPArch");

        [CommandMethod(ProjectCommandNames.PackageExport)]
        public void ExportPackage()
        {
            Run("lưu hồ sơ dự án", (doc, ed, service) =>
            {
                if (service.Pending != null)
                {
                    ed.WriteMessage("\nTP-Arch: thông tin dự án đang sửa trên tab chưa Lưu — hồ sơ lấy bản đã lưu trong bản vẽ.");
                }

                string folder = Path.GetDirectoryName(doc.Name) ?? string.Empty;
                var options = new PromptSaveFileOptions("\nLưu hồ sơ dự án")
                {
                    Filter = ProjectPackages.FileFilter,
                    DialogCaption = "TP-Arch — lưu hồ sơ dự án (mọi thiết lập + thư viện cá nhân)",
                    InitialFileName = Path.Combine(folder, ProjectPackages.SuggestFileName(service.GetCurrent().Info.Name, doc.Name)),
                };
                PromptFileNameResult picked = ed.GetFileNameForSave(options);
                if (picked.Status != PromptStatus.OK)
                {
                    return;
                }

                ProjectPackage package = BuildPackage(doc, service);
                string path = picked.StringResult.EndsWith(ProjectPackages.Extension, StringComparison.OrdinalIgnoreCase)
                    ? picked.StringResult
                    : picked.StringResult + ProjectPackages.Extension;
                File.WriteAllText(path, ProjectPackages.Serialize(package), new UTF8Encoding(false));
                ed.WriteMessage($"\nTP-Arch: đã lưu hồ sơ {path}\n  {ProjectPackages.Describe(package)}\n  Máy khác: tab Dự án › Nạp hồ sơ… → chọn file này.");
            });
        }

        [CommandMethod(ProjectCommandNames.PackageImport)]
        public void ImportPackage()
        {
            Run("nạp hồ sơ dự án", (doc, ed, service) =>
            {
                var options = new PromptOpenFileOptions("\nNạp hồ sơ dự án")
                {
                    Filter = ProjectPackages.FileFilter,
                    DialogCaption = "TP-Arch — nạp hồ sơ dự án",
                };
                PromptFileNameResult picked = ed.GetFileNameForOpen(options);
                if (picked.Status != PromptStatus.OK)
                {
                    return;
                }

                ProjectPackage package;
                try
                {
                    package = ProjectPackages.Deserialize(File.ReadAllText(picked.StringResult, Encoding.UTF8));
                }
                catch (InvalidDataException ex)
                {
                    ed.WriteMessage("\nTP-Arch: " + ex.Message);
                    return;
                }

                ed.WriteMessage("\nTP-Arch: " + ProjectPackages.Describe(package));
                var ask = new PromptKeywordOptions("\nNạp vào bản vẽ đang mở (thay các thiết lập cùng loại; đối tượng đã vẽ giữ nguyên, tự sao lưu trước)")
                {
                    AllowNone = true, AppendKeywordsToMessage = true,
                };
                ask.Keywords.Add("Load", "Nap", "Nạp");
                ask.Keywords.Add("Cancel", "Huy", "Hủy");
                ask.Keywords.Default = "Load";
                PromptResult answer = ed.GetKeywords(ask);
                if ((answer.Status != PromptStatus.OK && answer.Status != PromptStatus.None) || answer.StringResult == "Cancel")
                {
                    return;
                }

                string library = "Skip";
                if (package.Files.Count > 0)
                {
                    var files = new PromptKeywordOptions($"\nThư viện cá nhân trong hồ sơ ({package.Files.Count} file)") { AllowNone = true, AppendKeywordsToMessage = true };
                    files.Keywords.Add("Merge", "Them", "Thêm file chưa có");
                    files.Keywords.Add("Overwrite", "Ghide", "Ghi đè cả file trùng tên");
                    files.Keywords.Add("Skip", "Boqua", "Bỏ qua");
                    files.Keywords.Default = "Merge";
                    PromptResult choice = ed.GetKeywords(files);
                    if (choice.Status != PromptStatus.OK && choice.Status != PromptStatus.None)
                    {
                        return;
                    }

                    library = choice.Status == PromptStatus.None ? "Merge" : choice.StringResult;
                }

                string backup = SaveBackup(doc, service, includeLibrary: library == "Overwrite");
                Database db = doc.Database;
                int records = db.Run(tr =>
                {
                    int count = 0;
                    foreach (PackageRecord record in package.Records.Where(r => ProjectPackages.IncludeKey(r.Key)))
                    {
                        EnvelopeStore.WriteNamed(tr, db, record.Key, record.ToEnvelope());
                        count++;
                    }

                    return count;
                });

                (int written, int kept) = library == "Skip" ? (0, 0) : WriteLibrary(package, overwrite: library == "Overwrite");
                AfterSettingsReplaced(service);
                ed.WriteMessage($"\nTP-Arch: đã nạp {records} mục thiết lập"
                    + (library == "Skip" ? string.Empty : $", {written} file thư viện" + (kept > 0 ? $" (giữ {kept} file trùng tên của máy này)" : string.Empty))
                    + $". Bản sao lưu trước khi nạp: {backup}"
                    + "\n  Vẽ lại theo thiết lập mới: tab Khung nhìn › ⟳ Cập nhật tất cả; Cài đặt › Áp dụng lại cho tường.");
            });
        }

        [CommandMethod(ProjectCommandNames.ResetDefaults)]
        public void ResetDefaults()
        {
            Run("về mặc định", (doc, ed, service) =>
            {
                string names = string.Join("; ", ProjectPackages.ResetKeys.Select(ProjectPackages.DisplayName));
                bool? sure = AskYesNo(ed, $"\nĐưa {names} về MẶC ĐỊNH của tool? Giữ thông tin dự án, tầng, lưới, kiểu tường / cửa và mọi đối tượng; tự sao lưu trước",
                    defaultYes: false);
                if (sure != true)
                {
                    return;
                }

                string backup = SaveBackup(doc, service, includeLibrary: false);
                Database db = doc.Database;
                int removed = db.Run(tr => ProjectPackages.ResetKeys.Count(key => EnvelopeStore.RemoveNamed(tr, db, key)));
                AfterSettingsReplaced(service);
                ed.WriteMessage(removed > 0
                    ? $"\nTP-Arch: đã về mặc định ({removed} mục). Muốn lấy lại: Nạp hồ sơ… → {backup}"
                    : "\nTP-Arch: bản vẽ đang dùng mặc định sẵn — không có gì để đổi.");
            });
        }

        /// <summary>Hồ sơ của bản vẽ đang mở: mọi bản ghi TP-Arch trong NOD (trừ bản ghi riêng từng file) + thư viện cá nhân.</summary>
        private static ProjectPackage BuildPackage(Document doc, ProjectService service)
        {
            Database db = doc.Database;
            var package = new ProjectPackage
            {
                Created = DateTime.UtcNow.ToString("o", System.Globalization.CultureInfo.InvariantCulture),
                Tool = typeof(ProjectCommands).Assembly.GetName().Version?.ToString() ?? string.Empty,
                Drawing = Path.GetFileName(doc.Name),
                ProjectName = service.GetCurrent().Info.Name,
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
                        ProjectRuntime.Logger?.Error($"Bỏ qua bản ghi {entry.Key} khi lưu hồ sơ dự án.", ex);
                    }
                }
            });

            if (Directory.Exists(LibraryRoot))
            {
                foreach (string file in Directory.GetFiles(LibraryRoot, "*", SearchOption.AllDirectories))
                {
                    string relative = file.Substring(LibraryRoot.Length).TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                    var info = new FileInfo(file);
                    if (ProjectPackages.IncludeFile(relative) && info.Length <= ProjectPackages.MaxFileBytes)
                    {
                        package.Files.Add(PackageFile.From(relative, File.ReadAllBytes(file)));
                    }
                }
            }

            return package;
        }

        /// <summary>Ghi thư viện cá nhân của hồ sơ vào %AppData%\TPArch (chỉ đường dẫn an toàn). Trả về (số file ghi, số file trùng giữ lại).</summary>
        private static (int Written, int Kept) WriteLibrary(ProjectPackage package, bool overwrite)
        {
            int written = 0, kept = 0;
            foreach (PackageFile file in package.Files.Where(f => ProjectPackages.IncludeFile(f.Path)))
            {
                string target = Path.Combine(LibraryRoot, ProjectPackages.Normalize(file.Path).Replace('/', Path.DirectorySeparatorChar));
                if (File.Exists(target) && !overwrite)
                {
                    kept++;
                    continue;
                }

                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                File.WriteAllBytes(target, file.Bytes());
                written++;
            }

            return (written, kept);
        }

        /// <summary>Sao lưu hồ sơ hiện tại trước khi nạp / về mặc định → đường dẫn file. Thư viện cá nhân chỉ kèm khi sắp bị ghi đè.</summary>
        private static string SaveBackup(Document doc, ProjectService service, bool includeLibrary)
        {
            string folder = Path.Combine(LibraryRoot, ProjectPackages.BackupFolder);
            Directory.CreateDirectory(folder);
            string name = Path.GetFileNameWithoutExtension(ProjectPackages.SuggestFileName(service.GetCurrent().Info.Name, doc.Name));
            string path = Path.Combine(folder, $"{name} {DateTime.Now:yyyy-MM-dd HHmmss}{ProjectPackages.Extension}");
            ProjectPackage backup = BuildPackage(doc, service);
            if (!includeLibrary)
            {
                backup.Files.Clear();
            }
            File.WriteAllText(path, ProjectPackages.Serialize(backup), new UTF8Encoding(false));
            return path;
        }

        /// <summary>Thiết lập trong bản vẽ vừa thay → tab Dự án / Trục & Cos, tab Cài đặt, kho kiểu tường / cửa / cấu kiện nạp lại.</summary>
        private static void AfterSettingsReplaced(ProjectService service)
        {
            service.Pending = null;
            service.RaiseChanged();
            ProjectRuntime.Settings?.RaiseChanged();
        }
    }
}
