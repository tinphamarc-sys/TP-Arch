using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Interop;
using TPArch.Core.Persistence;
using Xunit;

namespace TPArch.Core.Tests.Interop
{
    /// <summary>So 3 chiều gốc / đối tác / của tôi (spec docs/specs/interop/README.md, ADR-0011).</summary>
    public class ChangeScannerTests
    {
        private static BimFingerprint Door(string id = "d1", long handle = 100, double x = 0, string size = "900x2200") => new BimFingerprint
        {
            BimId = id,
            Kind = BimKinds.Door,
            Handle = handle,
            Block = "TPA_CUA_D1",
            X = x,
            Layer = "A-DOOR",
            Attributes = new Dictionary<string, string> { ["MA"] = "D1", ["KICHTHUOC"] = size },
            Dynamic = new Dictionary<string, string> { ["RCUA"] = "900" },
        };

        /// <summary>Đối tượng trong file: hiện trạng sửa từ gốc bằng <paramref name="edit"/>, vân tay = gốc.</summary>
        private static ScannedObject Scanned(BimFingerprint stored, Action<BimFingerprint>? edit = null, long? handle = null)
        {
            BimFingerprint actual = stored.Clone();
            edit?.Invoke(actual);
            if (handle.HasValue)
            {
                actual.Handle = handle.Value;
            }

            return new ScannedObject(actual, stored);
        }

        [Fact]
        public void Untouched_File_Has_No_Changes()
        {
            BimFingerprint door = Door();

            List<PartnerChange> changes = ChangeScanner.Compare(new[] { Scanned(door) }, new[] { door }, new[] { Scanned(door) });

            Assert.Empty(changes);
        }

        [Fact]
        public void Partner_Edits_Attribute_And_Moves_Door_Can_Apply()
        {
            BimFingerprint door = Door();
            ScannedObject theirs = Scanned(door, a => { a.Attributes["KICHTHUOC"] = "1000x2200"; a.X = 350; a.Dynamic["RCUA"] = "1000"; });

            PartnerChange change = Assert.Single(ChangeScanner.Compare(new[] { theirs }, new[] { door }, new[] { Scanned(door) }));

            Assert.Equal(ChangeTypes.Modified, change.ChangeType);
            Assert.True(change.CanApply);
            Assert.Contains(change.Fields, f => f.Field == ChangeFields.Position && f.After.Contains("dời 350"));
            FieldChange size = Assert.Single(change.Fields, f => f.Field == "attr:KICHTHUOC");
            Assert.Equal("900x2200", size.Before);
            Assert.Equal("1000x2200", size.After);
            Assert.Equal("900x2200", size.Mine);
            Assert.Contains(change.Fields, f => f.Field == "dyn:RCUA" && f.After == "1000");
            Assert.Contains("Cửa", change.Summary);
        }

        [Fact]
        public void Both_Sides_Edit_Same_Field_Is_Conflict()
        {
            BimFingerprint door = Door();
            ScannedObject theirs = Scanned(door, a => a.Attributes["KICHTHUOC"] = "1000x2200");
            ScannedObject mine = Scanned(door, a => a.Attributes["KICHTHUOC"] = "800x2200");

            PartnerChange change = Assert.Single(ChangeScanner.Compare(new[] { theirs }, new[] { door }, new[] { mine }));

            Assert.True(change.Conflict);
            Assert.False(change.CanApply);
            Assert.Contains("KICHTHUOC", change.ConflictReason);
            Assert.Equal("800x2200", change.Fields[0].Mine);
        }

        [Fact]
        public void Different_Fields_On_Each_Side_Do_Not_Conflict()
        {
            BimFingerprint door = Door();
            ScannedObject theirs = Scanned(door, a => a.Attributes["KICHTHUOC"] = "1000x2200");
            ScannedObject mine = Scanned(door, a => a.X = 500); // tôi dời, đối tác đổi kích thước

            PartnerChange change = Assert.Single(ChangeScanner.Compare(new[] { theirs }, new[] { door }, new[] { mine }));

            Assert.False(change.Conflict);
        }

        [Fact]
        public void Same_Edit_On_Both_Sides_Is_Not_Conflict()
        {
            BimFingerprint door = Door();
            ScannedObject theirs = Scanned(door, a => a.Attributes["KICHTHUOC"] = "1000x2200");
            ScannedObject mine = Scanned(door, a => a.Attributes["KICHTHUOC"] = "1000x2200");

            Assert.False(ChangeScanner.Compare(new[] { theirs }, new[] { door }, new[] { mine }).Single().Conflict);
        }

        [Fact]
        public void Partner_Edit_On_Object_I_Deleted_Is_Conflict()
        {
            BimFingerprint door = Door();
            ScannedObject theirs = Scanned(door, a => a.X = 200);

            PartnerChange change = Assert.Single(ChangeScanner.Compare(new[] { theirs }, new[] { door }, Array.Empty<ScannedObject>()));

            Assert.True(change.Conflict);
            Assert.Equal(0, change.MyHandle);
        }

        [Fact]
        public void Copy_In_Partner_File_Is_New_Object_And_Original_Stays()
        {
            BimFingerprint door = Door();
            ScannedObject original = Scanned(door);
            ScannedObject copy = Scanned(door, a => a.X = 3000, handle: 555);

            PartnerChange change = Assert.Single(ChangeScanner.Compare(new[] { original, copy }, new[] { door }, new[] { Scanned(door) }));

            Assert.Equal(ChangeTypes.Copied, change.ChangeType);
            Assert.Equal(555, change.TheirHandle);
            Assert.Equal(100, change.MyHandle);
        }

        [Fact]
        public void Lone_Copy_Of_Missing_Original_Is_Modified_Original()
        {
            // MIRROR (xóa bản gốc) / cắt + dán: bản mới thay chỗ bản gốc → "sửa", không phải "bản sao + đã xóa".
            BimFingerprint door = Door();
            ScannedObject mirrored = Scanned(door, a => { a.X = 40; a.ScaleY = -1; }, handle: 777);

            PartnerChange change = Assert.Single(ChangeScanner.Compare(new[] { mirrored }, new[] { door }, new[] { Scanned(door) }));

            Assert.Equal(ChangeTypes.Modified, change.ChangeType);
            Assert.Equal(777, change.TheirHandle);
            Assert.Equal(100, change.MyHandle);
            Assert.NotNull(change.Field(ChangeFields.Position));
            Assert.NotNull(change.Field(ChangeFields.Mirror));
        }

        [Fact]
        public void Two_Copies_Of_Missing_Original_Stay_Copies_And_Original_Is_Deleted()
        {
            BimFingerprint door = Door();
            ScannedObject first = Scanned(door, a => a.X = 3000, handle: 555);
            ScannedObject second = Scanned(door, a => a.X = 6000, handle: 556);

            List<PartnerChange> changes = ChangeScanner.Compare(new[] { first, second }, new[] { door }, new[] { Scanned(door) });

            Assert.Equal(2, changes.Count(c => c.ChangeType == ChangeTypes.Copied));
            Assert.Single(changes, c => c.ChangeType == ChangeTypes.Deleted);
        }

        private const string Sent = "2026-10-25T08:00:00Z";
        private const string Later = "2026-10-25T09:30:00Z";

        private static BimFingerprint Stamped(string id, long handle, string at, double x = 0, string kind = BimKinds.Door)
        {
            BimFingerprint fingerprint = Door(id, handle, x);
            fingerprint.WrittenAt = at;
            fingerprint.Kind = kind;
            return fingerprint;
        }

        /// <summary>Đối tượng tool vừa ghi: hiện trạng = vân tay.</summary>
        private static ScannedObject Fresh(BimFingerprint fingerprint) => new ScannedObject(fingerprint.Clone(), fingerprint);

        [Fact]
        public void Partner_With_Tool_Moved_Door_Is_Compared_With_My_File()
        {
            // Đối tác có TP-Arch dời cửa → tool bên đó vẽ lại, đóng vân tay mới (gốc lúc gửi mất) → so với vân tay bên bạn.
            BimFingerprint untouched = Stamped("u", 50, Sent);
            BimFingerprint mine = Stamped("d", 100, Sent, x: 0);
            BimFingerprint theirs = Stamped("d", 300, Later, x: 600);

            List<PartnerChange> changes = ChangeScanner.Compare(
                new[] { Fresh(untouched), Fresh(theirs) }, new[] { untouched, theirs }, new[] { Fresh(untouched), Fresh(mine) });

            PartnerChange change = Assert.Single(changes);
            Assert.Equal(ChangeTypes.Modified, change.ChangeType);
            Assert.Equal(100, change.MyHandle);
            Assert.Same(mine, change.Base);
            Assert.NotNull(change.Field(ChangeFields.Position));
            Assert.True(change.CanApply);
            Assert.Contains("TP-Arch", change.Note);
        }

        [Fact]
        public void Partner_With_Tool_Deleted_Door_Is_Found_Without_Their_Index()
        {
            BimFingerprint untouched = Stamped("u", 50, Sent);
            BimFingerprint restamped = Stamped("r", 60, Sent);
            BimFingerprint deleted = Stamped("d", 100, Sent);
            BimFingerprint theirR = Stamped("r", 61, Later);

            // Mục lục bên đối tác đã ghi lại khi lưu → không còn "d".
            List<PartnerChange> changes = ChangeScanner.Compare(
                new[] { Fresh(untouched), Fresh(theirR) }, new[] { untouched, theirR }, new[] { Fresh(untouched), Fresh(restamped), Fresh(deleted) });

            PartnerChange change = Assert.Single(changes, c => c.ChangeType == ChangeTypes.Deleted);
            Assert.Equal("d", change.BimId);
            Assert.True(change.CanApply);
        }

        [Fact]
        public void Partner_With_Tool_Missing_Object_Written_After_Send_Is_Conflict()
        {
            BimFingerprint untouched = Stamped("u", 50, Sent);
            BimFingerprint mineR = Stamped("r", 60, Sent);
            BimFingerprint theirR = Stamped("r", 61, Later);
            BimFingerprint addedByMe = Stamped("n", 100, "2026-10-25T08:30:00Z");

            List<PartnerChange> changes = ChangeScanner.Compare(
                new[] { Fresh(untouched), Fresh(theirR) }, new[] { untouched, theirR }, new[] { Fresh(untouched), Fresh(mineR), Fresh(addedByMe) });

            PartnerChange change = Assert.Single(changes, c => c.ChangeType == ChangeTypes.Deleted);
            Assert.True(change.Conflict);
        }

        [Fact]
        public void Partner_With_Tool_New_Door_Is_Added()
        {
            BimFingerprint untouched = Stamped("u", 50, Sent);
            BimFingerprint mineR = Stamped("r", 60, Sent);
            BimFingerprint theirR = Stamped("r", 61, Later);
            BimFingerprint added = Stamped("new", 70, Later);

            List<PartnerChange> changes = ChangeScanner.Compare(
                new[] { Fresh(untouched), Fresh(theirR), Fresh(added) }, new[] { untouched, theirR, added }, new[] { Fresh(untouched), Fresh(mineR) });

            PartnerChange change = Assert.Single(changes, c => c.ChangeType == ChangeTypes.Added);
            Assert.Equal("new", change.BimId);
        }

        [Fact]
        public void Tag_Redrawn_By_Partner_Tool_Is_Not_A_Change()
        {
            // Tag sinh từ mô hình: tool bên đối tác vẽ lại chỗ khác ≠ đối tác sửa tay.
            BimFingerprint untouched = Stamped("u", 50, Sent);
            BimFingerprint mineTag = Stamped("t", 100, Sent, kind: BimKinds.Tag);
            BimFingerprint theirTag = Stamped("t", 200, Later, x: 900, kind: BimKinds.Tag);

            List<PartnerChange> changes = ChangeScanner.Compare(
                new[] { Fresh(untouched), Fresh(theirTag) }, new[] { untouched, theirTag }, new[] { Fresh(untouched), Fresh(mineTag) });

            Assert.Empty(changes);
        }

        [Fact]
        public void Without_Partner_Tool_My_New_Object_Is_Not_Reported()
        {
            // Đối tác không có TP-Arch: thứ bạn thêm sau khi gửi không có trong file đối tác — không phải "đã xóa".
            BimFingerprint untouched = Stamped("u", 50, Sent);
            BimFingerprint addedByMe = Stamped("n", 100, Later);

            Assert.Empty(ChangeScanner.Compare(new[] { Fresh(untouched) }, new[] { untouched }, new[] { Fresh(untouched), Fresh(addedByMe) }));
        }

        private static BimFingerprint WallAt(double x, double y, double rotation = 0) => new BimFingerprint
        {
            BimId = "w",
            Kind = BimKinds.Wall,
            Handle = 10,
            Block = "TPA_TUONG_T200_00000000",
            X = x,
            Y = y,
            Rotation = rotation,
        };

        [Fact]
        public void Door_Moved_Together_With_Wall_Keeps_Only_Wall_Move()
        {
            // Đối tác chọn tường + cửa rồi ROTATE 90° quanh gốc: cửa đi theo tường → không áp dời cửa lần nữa.
            BimFingerprint wall = WallAt(0, 0);
            BimFingerprint door = Door("d", 100, x: 2000);
            ScannedObject wallTheirs = Scanned(wall, a => a.Rotation = Math.PI / 2);
            ScannedObject doorTheirs = Scanned(door, a => { a.X = 0; a.Y = 2000; a.Rotation = Math.PI / 2; a.Attributes["MA"] = "D9"; });

            List<PartnerChange> changes = ChangeScanner.Compare(new[] { wallTheirs, doorTheirs }, new[] { wall, door }, new[] { Scanned(wall), Scanned(door) });

            Assert.Equal(2, changes.Count);
            PartnerChange doorChange = Assert.Single(changes, c => c.Kind == BimKinds.Door);
            Assert.Null(doorChange.Field(ChangeFields.Position));
            Assert.Null(doorChange.Field(ChangeFields.Rotation));
            Assert.NotNull(doorChange.Field(ChangeFields.AttributePrefix + "MA"));
        }

        [Fact]
        public void Door_Moved_Alone_Keeps_Its_Move()
        {
            BimFingerprint wall = WallAt(0, 0);
            BimFingerprint door = Door("d", 100, x: 2000);
            ScannedObject wallTheirs = Scanned(wall, a => a.X = 500);
            ScannedObject doorTheirs = Scanned(door, a => a.X = 3000);

            List<PartnerChange> changes = ChangeScanner.Compare(new[] { wallTheirs, doorTheirs }, new[] { wall, door }, new[] { Scanned(wall), Scanned(door) });

            Assert.NotNull(Assert.Single(changes, c => c.Kind == BimKinds.Door).Field(ChangeFields.Position));
        }

        [Fact]
        public void Door_Copied_With_Wall_Copy_Is_Dropped()
        {
            BimFingerprint wall = WallAt(0, 0);
            BimFingerprint door = Door("d", 100, x: 2000);
            ScannedObject wallCopy = Scanned(wall, a => a.Y = 4000, handle: 900);
            ScannedObject doorCopy = Scanned(door, a => a.Y = 4000, handle: 901);

            List<PartnerChange> changes = ChangeScanner.Compare(
                new[] { Scanned(wall), Scanned(door), wallCopy, doorCopy }, new[] { wall, door }, new[] { Scanned(wall), Scanned(door) });

            PartnerChange change = Assert.Single(changes);
            Assert.Equal(BimKinds.Wall, change.Kind);
            Assert.Equal(ChangeTypes.Copied, change.ChangeType);
        }

        [Fact]
        public void Missing_From_Partner_File_Is_Deleted_Unless_Gone_Here_Too()
        {
            BimFingerprint a = Door("a", 100);
            BimFingerprint b = Door("b", 101);

            List<PartnerChange> changes = ChangeScanner.Compare(Array.Empty<ScannedObject>(), new[] { a, b }, new[] { Scanned(a) });

            PartnerChange deleted = Assert.Single(changes);
            Assert.Equal(ChangeTypes.Deleted, deleted.ChangeType);
            Assert.Equal("a", deleted.BimId);
            Assert.Same(a, deleted.Base);
            Assert.True(deleted.CanApply);
        }

        [Fact]
        public void Deleted_By_Partner_But_Edited_By_Me_Is_Conflict()
        {
            BimFingerprint a = Door("a", 100);

            PartnerChange change = Assert.Single(ChangeScanner.Compare(Array.Empty<ScannedObject>(), new[] { a }, new[] { Scanned(a, x => x.X = 900) }));

            Assert.True(change.Conflict);
            Assert.Contains("Vị trí", change.ConflictReason);
        }

        [Fact]
        public void Block_Without_Fingerprint_Is_Added()
        {
            var plain = new BimFingerprint { Kind = BimKinds.Door, Handle = 900, Block = "TPA_CUA_D2" };

            PartnerChange change = Assert.Single(ChangeScanner.Compare(new[] { new ScannedObject(plain, null) }, Array.Empty<BimFingerprint>(), Array.Empty<ScannedObject>()));

            Assert.Equal(ChangeTypes.Added, change.ChangeType);
            Assert.Contains("chưa có dữ liệu BIM", change.Summary);
        }

        [Fact]
        public void Diff_Detects_Rotation_Mirror_Scale_Layer_And_Ignores_Tiny_Moves()
        {
            BimFingerprint before = Door();
            BimFingerprint after = before.Clone();
            after.X = 0.2; // dưới 0,5 mm
            after.Rotation = Math.PI / 2;
            after.ScaleX = -1;
            after.Layer = "0";

            List<string> fields = ChangeScanner.Diff(before, after).Select(f => f.Field).ToList();

            Assert.Equal(new[] { ChangeFields.Rotation, ChangeFields.Mirror, ChangeFields.Layer }, fields);
            Assert.Empty(ChangeScanner.Diff(before, before.Clone()));
            after.Rotation = before.Rotation + (2 * Math.PI); // xoay đủ vòng = không đổi
            Assert.DoesNotContain(ChangeScanner.Diff(before, after), f => f.Field == ChangeFields.Rotation);
        }

        [Fact]
        public void Attribute_Names_Compare_Ignoring_Case()
        {
            BimFingerprint before = Door();
            BimFingerprint after = before.Clone();
            after.Attributes = new Dictionary<string, string> { ["ma"] = "D1", ["kichthuoc"] = "900x2200" };

            Assert.Empty(ChangeScanner.Diff(before, after));
        }

        [Fact]
        public void Index_Keeps_Originals_Only_And_Round_Trips()
        {
            BimFingerprint door = Door();
            var objects = new[] { Scanned(door), Scanned(door, handle: 555) };

            BimIndex index = InteropStorage.BuildIndex(objects, new DateTime(2026, 10, 25, 8, 0, 0, DateTimeKind.Utc));
            BimIndex back = InteropStorage.Index.Unwrap(InteropStorage.Index.Wrap(index));

            BimFingerprint item = Assert.Single(back.Items);
            Assert.Equal(100, item.Handle);
            Assert.Equal("2026-10-25T08:00:00Z", back.SavedAt);
            Assert.Equal("900x2200", item.Attributes["kichthuoc"]);
        }

        [Fact]
        public void Fingerprint_Json_Uses_Simple_Maps_And_Old_Json_Gets_Defaults()
        {
            string json = JsonCodec.Serialize(Door());
            BimFingerprint bare = JsonCodec.Deserialize<BimFingerprint>("{\"id\":\"x\"}");

            Assert.Contains("\"KICHTHUOC\":\"900x2200\"", json);
            Assert.Equal(1, bare.ScaleX);
            Assert.Empty(bare.Attributes);
            Assert.True(InteropStorage.IsFingerprint(InteropStorage.Fingerprints.Wrap(bare)));
        }

        [Fact]
        public void Change_Carries_Partner_State_And_Log_Entry()
        {
            BimFingerprint door = Door();
            ScannedObject theirs = Scanned(door, a => a.X = 350);

            PartnerChange change = ChangeScanner.Compare(new[] { theirs }, new[] { door }, new[] { Scanned(door) }).Single();
            change.SourceFile = @"C:\doitac\mb.dwg";
            change.ApplyStatus = ApplyStatuses.Applied;
            var log = new ChangeLog();
            log.Append(new[] { ChangeLog.EntryFor(change, new DateTime(2026, 10, 25, 9, 0, 0, DateTimeKind.Utc)) });
            ChangeLog back = ChangeLogStorage.Serializer.Unwrap(ChangeLogStorage.Serializer.Wrap(log));

            Assert.Equal(350, change.Theirs!.X);
            Assert.Equal(0, change.Base!.X);
            Assert.NotNull(change.Field(ChangeFields.Position));
            Assert.Null(change.Field(ChangeFields.Layer));
            ChangeLogEntry entry = Assert.Single(back.Entries);
            Assert.Equal("mb.dwg", entry.File);
            Assert.Equal(ApplyStatuses.Applied, entry.Result);
            Assert.Equal("Đã áp", ApplyStatuses.DisplayName(entry.Result));
            Assert.True(ApplyStatuses.IsDone(ApplyStatuses.Partial));
        }

        [Fact]
        public void Change_Log_Keeps_Newest_Entries()
        {
            var log = new ChangeLog();
            log.Append(Enumerable.Range(0, ChangeLog.MaxEntries + 20).Select(i => new ChangeLogEntry { BimId = i.ToString() }));

            Assert.Equal(ChangeLog.MaxEntries, log.Entries.Count);
            Assert.Equal("20", log.Entries[0].BimId);
        }
    }
}
