using System;
using System.Collections.Generic;
using System.Runtime.Serialization;
using TPArch.Core.Persistence;

namespace TPArch.Core.Settings
{
    /// <summary>
    /// Đọc các file mặc định trong thư mục standards/ thành <see cref="ProjectSettings"/>.
    /// Chỉ nhận NỘI DUNG chuỗi JSON (việc đọc file nằm ở TPArch.Standards) để test được trong Core.
    /// File thiếu (null / rỗng) → dùng giá trị mặc định trong code cho phần đó.
    /// </summary>
    public static class StandardsParser
    {
        public const string ProjectDefaultsFile = "project-defaults.json";
        public const string MaterialsFile = "materials.json";
        public const string DoorTypesFile = "door-types.json";
        public const string LayersFile = "layers.json";
        public const string NamingFile = "naming.json";
        public const string SymbolsFile = "symbols.json";

        public static readonly IReadOnlyList<string> FileNames = new[]
        {
            ProjectDefaultsFile, MaterialsFile, DoorTypesFile, LayersFile, NamingFile, SymbolsFile,
        };

        /// <param name="readFile">Hàm trả về nội dung file theo tên (null nếu không có).</param>
        public static ProjectSettings Parse(Func<string, string?> readFile)
        {
            if (readFile is null)
            {
                throw new ArgumentNullException(nameof(readFile));
            }

            var settings = new ProjectSettings();

            ProjectDefaultsFileDto? defaults = TryRead<ProjectDefaultsFileDto>(readFile, ProjectDefaultsFile);
            if (defaults != null)
            {
                settings.DrawingScale = defaults.DrawingScale;
                settings.PaperTextHeightMm = defaults.PaperTextHeightMm;
                settings.Levels = defaults.Levels ?? new LevelSettings();
                settings.WallHeight = defaults.WallHeight ?? new WallHeightSettings();
                settings.Grid = defaults.Grid ?? new Grids.GridTolerances();
                settings.Dim = defaults.Dim ?? new DimSettings();
                settings.Construction = defaults.Construction ?? new ConstructionSettings();
            }

            settings.Materials = TryRead<MaterialsFileDto>(readFile, MaterialsFile)?.Materials ?? new List<MaterialDefinition>();
            settings.DoorTypes = TryRead<DoorTypesFileDto>(readFile, DoorTypesFile)?.DoorTypes ?? new List<DoorTypeDefinition>();
            settings.Layers = TryRead<LayersFileDto>(readFile, LayersFile)?.Layers ?? new List<LayerDefinition>();
            NamingFileDto? naming = TryRead<NamingFileDto>(readFile, NamingFile);
            settings.Naming = new NamingSettings
            {
                Rules = naming?.Rules ?? new List<NamingRule>(),
                GroupBlock = string.IsNullOrWhiteSpace(naming?.GroupBlock) ? TPArch.Core.Project.GroupBlockNames.DefaultPattern : naming!.GroupBlock!,
            };

            settings.TagSymbols = TryRead<SymbolsFileDto>(readFile, SymbolsFile)?.TagSymbols ?? new TagSymbolSettings();

            settings.Materials.RemoveAll(x => x is null);
            settings.DoorTypes.RemoveAll(x => x is null);
            settings.Layers.RemoveAll(x => x is null);
            settings.Naming.Rules.RemoveAll(x => x is null);
            return settings;
        }

        private static T? TryRead<T>(Func<string, string?> readFile, string fileName)
            where T : class
        {
            string? json = readFile(fileName);
            if (string.IsNullOrWhiteSpace(json))
            {
                return null;
            }

            try
            {
                return JsonCodec.Deserialize<T>(json!);
            }
            catch (Exception ex) when (ex is SerializationException || ex is System.Xml.XmlException || ex is System.IO.InvalidDataException || ex is ArgumentException)
            {
                throw new System.IO.InvalidDataException($"File standards/{fileName} không đúng định dạng: {ex.Message}", ex);
            }
        }

        // Cấu trúc của từng file JSON trong standards/ (trường lạ như "note", "rules" mô tả được bỏ qua).

        [DataContract]
        private sealed class ProjectDefaultsFileDto
        {
            [DataMember(Name = "drawingScale")]
            public double DrawingScale { get; set; } = 50;

            [DataMember(Name = "paperTextHeightMm")]
            public double PaperTextHeightMm { get; set; } = 2.5;

            [DataMember(Name = "levels")]
            public LevelSettings? Levels { get; set; }

            [DataMember(Name = "wallHeight")]
            public WallHeightSettings? WallHeight { get; set; }

            [DataMember(Name = "grid")]
            public Grids.GridTolerances? Grid { get; set; }

            [DataMember(Name = "dim")]
            public DimSettings? Dim { get; set; }

            [DataMember(Name = "construction")]
            public ConstructionSettings? Construction { get; set; }

            [OnDeserializing]
            private void OnDeserializing(StreamingContext context)
            {
                DrawingScale = 50;
                PaperTextHeightMm = 2.5;
            }
        }

        [DataContract]
        private sealed class MaterialsFileDto
        {
            [DataMember(Name = "materials")]
            public List<MaterialDefinition>? Materials { get; set; }
        }

        [DataContract]
        private sealed class DoorTypesFileDto
        {
            [DataMember(Name = "doorTypes")]
            public List<DoorTypeDefinition>? DoorTypes { get; set; }
        }

        [DataContract]
        private sealed class LayersFileDto
        {
            [DataMember(Name = "layers")]
            public List<LayerDefinition>? Layers { get; set; }
        }

        [DataContract]
        private sealed class NamingFileDto
        {
            [DataMember(Name = "rules")]
            public List<NamingRule>? Rules { get; set; }

            [DataMember(Name = "groupBlock")]
            public string? GroupBlock { get; set; }
        }

        [DataContract]
        private sealed class SymbolsFileDto
        {
            [DataMember(Name = "tagSymbols")]
            public TagSymbolSettings? TagSymbols { get; set; }
        }
    }
}
