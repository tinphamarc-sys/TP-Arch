using System.Runtime.Serialization;

namespace TPArch.Core.Grids
{
    /// <summary>
    /// Sai số / ngưỡng của lưới trục v2 (spec grid-v2 mục Dữ liệu "Sai số"). Mặc định ở đây; ghi đè trong
    /// standards/project-defaults.json mục "grid". Góc lưu ĐỘ (dễ đọc trong file), dùng qua thuộc tính *Radians.
    /// </summary>
    [DataContract]
    public sealed class GridTolerances
    {
        public GridTolerances()
        {
            SetDefaults();
        }

        /// <summary>Hai trục coi là song song khi lệch góc không quá giá trị này (độ).</summary>
        [DataMember(Name = "parallelDegrees", Order = 1)]
        public double ParallelDegrees { get; set; }

        /// <summary>Gộp nút / giao điểm cách nhau không quá giá trị này (mm).</summary>
        [DataMember(Name = "nodeMerge", Order = 2)]
        public double NodeMerge { get; set; }

        /// <summary>Chia dây cung: dây lệch khỏi cung không quá (mm).</summary>
        [DataMember(Name = "chordSagitta", Order = 3)]
        public double ChordSagitta { get; set; }

        /// <summary>Gợi ý gộp nhóm: lệch góc tối đa (độ) giữa các nét CAD coi là song song / đồng tâm (nét vẽ tay hay lệch nhỏ).</summary>
        [DataMember(Name = "suggestDegrees", Order = 4)]
        public double SuggestDegrees { get; set; }

        /// <summary>Gợi ý gộp nhóm: sai số vị trí (mm) — tâm cung, điểm đồng quy của quạt.</summary>
        [DataMember(Name = "suggestDistance", Order = 5)]
        public double SuggestDistance { get; set; }

        /// <summary>Gợi ý gộp nhóm: làm tròn khoảng cách đo được tới bội số này (mm; 0 = không làm tròn).</summary>
        [DataMember(Name = "suggestRound", Order = 6)]
        public double SuggestRound { get; set; }

        /// <summary>Kiểm tra lưới: hai trục lệch góc trong khoảng (min, max) độ → "gần song song, có thể vẽ nhầm".</summary>
        [DataMember(Name = "lintNearParallelMinDegrees", Order = 7)]
        public double LintNearParallelMinDegrees { get; set; }

        [DataMember(Name = "lintNearParallelMaxDegrees", Order = 8)]
        public double LintNearParallelMaxDegrees { get; set; }

        /// <summary>Kiểm tra lưới: hai trục song song cách nhau dưới giá trị này (mm) → "gần trùng".</summary>
        [DataMember(Name = "lintNearCoincident", Order = 9)]
        public double LintNearCoincident { get; set; }

        /// <summary>Kiểm tra lưới: hai nút khác nhau cách nhau dưới giá trị này (mm) → "nút quá sát".</summary>
        [DataMember(Name = "lintNodeTooClose", Order = 10)]
        public double LintNodeTooClose { get; set; }

        public double ParallelRadians => Geometry.Angles.ToRadians(ParallelDegrees);

        public double SuggestRadians => Geometry.Angles.ToRadians(SuggestDegrees);

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context) => SetDefaults();

        private void SetDefaults()
        {
            ParallelDegrees = 0.01;
            NodeMerge = 1;
            ChordSagitta = 2;
            SuggestDegrees = 0.1;
            SuggestDistance = 5;
            SuggestRound = 5;
            LintNearParallelMinDegrees = 0.1;
            LintNearParallelMaxDegrees = 1;
            LintNearCoincident = 50;
            LintNodeTooClose = 100;
        }
    }
}
