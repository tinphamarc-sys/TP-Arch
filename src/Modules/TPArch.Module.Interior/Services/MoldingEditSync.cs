using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Interior;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Interior;

namespace TPArch.Module.Interior.Services
{
    /// <summary>
    /// Chỉ trần / len vừa bị sửa bằng lệnh AutoCAD (AGENTS mục 29, 37: hình sau lệnh giữ nguyên, không trả về; spec interior/ceiling-molding.md "Sửa bằng lệnh AutoCAD"). Mép chỉ (mặt cắt: nét đáy) mang dữ
    /// liệu: dời, xoay, lật, phóng, kéo, cắt, chép mép → số liệu đọc theo hình, nét gân nắn theo tại chỗ. Sửa hoặc xóa riêng một nét gân → nét đó là của người dùng, tool thôi vẽ. Xóa mép =
    /// xóa chỉ; tách mép ra (EXPLODE, đóng block) → các nét còn lại thành nét thường. Gọi trong lệnh (transaction ghi), trừ <see cref="NeedsSync"/>.
    /// </summary>
    internal sealed class MoldingEditSync
    {
        private static readonly RXClass PolylineClass = RXObject.GetClass(typeof(Polyline));

        /// <summary>Phần mép của chỉ đã mất nằm trên mép chỉ khác từ chừng này = hai chỉ vừa được nối làm một (JOIN, FILLET — góc bo thì hụt một đoạn).</summary>
        private const double Joined = 0.5;

        private readonly Transaction _tr;
        private readonly Database _db;

        /// <summary>Handle mép chỉ gốc → nét mang dấu của nó mà nó không liệt kê (chép theo, tách ra, OOPS đưa lại), chưa ai nhận.</summary>
        private readonly Dictionary<long, List<long>> _strays = new Dictionary<long, List<long>>();

        private readonly List<Polyline> _gone = new List<Polyline>();

        /// <summary>Handle mép chỉ đã mất → handle mép chỉ mà nó vừa được nối vào.</summary>
        private readonly Dictionary<long, long> _into = new Dictionary<long, long>();

        private readonly SortedDictionary<long, Polyline> _live = new SortedDictionary<long, Polyline>();

        /// <summary>Nét chỉ gốc vừa bị cắt không còn chỗ dùng: khúc tách ra nhận lại nét nào đúng chỗ của nó, còn thừa thì xóa.</summary>
        private readonly HashSet<long> _spare = new HashSet<long>();

        private readonly List<long> _mine = new List<long>();

        /// <summary>Handle chỉ gốc → số liệu của nó LÚC TRƯỚC lượt này, cho khúc AutoCAD tách ra (chỉ gốc ghi lại trước, đầu vừa bị cắt của nó không phải đầu của khúc kia).</summary>
        private readonly Dictionary<long, CeilingMolding?> _sources = new Dictionary<long, CeilingMolding?>();

        private HashSet<string>? _ids;
        private List<Room>? _rooms;

        private MoldingEditSync(Transaction tr, Database db)
        {
            _tr = tr;
            _db = db;
        }

        /// <summary>Số chỉ vừa ghi lại.</summary>
        public int Changed { get; private set; }

        /// <summary>Số chỉ đã mất.</summary>
        public int Erased { get; private set; }

        /// <summary>Số chỉ trên mặt cắt thành nét thường vì nét đáy bị bẻ gãy, uốn cong.</summary>
        public int Broken { get; private set; }

        /// <summary>Phạm vi có mép chỉ vừa đổi hình / bị xóa / được đưa lại / là bản chép, hoặc nét gân vừa bị sửa riêng → cần lệnh đồng bộ (chỉ đọc). Chỉ đổi màu, layer → không.</summary>
        public static bool NeedsSync(Transaction tr, Database db, ICollection<long> scope)
        {
            var asked = new HashSet<long>();
            foreach (long handle in scope)
            {
                try
                {
                    if (!(Open(tr, db, handle) is Entity obj))
                    {
                        continue;
                    }

                    if (MoldingEntities.IsCarrier(obj))
                    {
                        if (obj.IsErased || EditSync.WasRestored(db, handle) || MoldingEntities.Changed((Polyline)obj))
                        {
                            return true;
                        }

                        continue;
                    }

                    long owner = MoldingEntities.PartOwner(obj);
                    if (owner == 0)
                    {
                        continue;
                    }

                    Polyline? carrier = Carrier(tr, db, owner);
                    bool listed = MoldingEntities.ReadMark(carrier)?.Parts.Contains(handle) == true;
                    if (listed ? asked.Add(owner) && IsDisturbed(tr, db, carrier!) : !obj.IsErased)
                    {
                        return true;
                    }
                }
                catch (Autodesk.AutoCAD.Runtime.Exception)
                {
                    // Không mở được (đang xóa / UNDO) — bỏ qua.
                }
            }

            return false;
        }

        public static MoldingEditSync Run(Transaction tr, Database db, ICollection<long> scope)
        {
            var sync = new MoldingEditSync(tr, db);
            sync.Collect(scope);
            sync.Rejoin();
            sync.FindJoined();
            foreach (Polyline piece in sync._live.Values.Where(MoldingEntities.IsCopy))
            {
                sync.Source(MoldingEntities.ReadMark(piece)!.Self);
            }

            foreach (Polyline carrier in sync._live.Values.OrderBy(c => MoldingEntities.IsCopy(c)).ToList()) // chỉ gốc nhận nét của nó trước, bản chép / khúc tách ra nhận sau
            {
                sync.Settle(carrier);
            }

            sync.LetGo();
            sync.Leave();
            sync._mine.ForEach(handle => EditSync.ForgetRestored(db, handle)); // đã nhận lại: lần sửa sau là sửa thường
            return sync;
        }

        private void Collect(ICollection<long> scope)
        {
            var owners = new HashSet<long>();
            foreach (long handle in scope)
            {
                if (!(Open(_tr, _db, handle) is Entity obj))
                {
                    continue;
                }

                if (obj is Polyline line && MoldingEntities.IsCarrier(line))
                {
                    _mine.Add(handle);
                    if (line.IsErased)
                    {
                        _gone.Add(line);
                        continue;
                    }

                    if (EditSync.WasRestored(_db, handle))
                    {
                        MoldingWriter.Revive(_tr, _db, line);
                    }

                    _live[handle] = line;
                    continue;
                }

                long owner = MoldingEntities.PartOwner(obj);
                if (owner == 0)
                {
                    continue;
                }

                _mine.Add(handle);
                owners.Add(owner);
                if (!obj.IsErased && MoldingEntities.ReadMark(Carrier(_tr, _db, owner))?.Parts.Contains(handle) != true)
                {
                    if (!_strays.TryGetValue(owner, out List<long>? list))
                    {
                        _strays[owner] = list = new List<long>();
                    }

                    list.Add(handle);
                }
            }

            foreach (long owner in owners)
            {
                if (Carrier(_tr, _db, owner) is Polyline carrier)
                {
                    _live[owner] = carrier;
                }
            }
        }

        /// <summary>Đọc rồi ghi lại một chỉ: hình trên màn hình giữ nguyên, số liệu và các nét theo nó khớp lại.</summary>
        private void Settle(Polyline carrier)
        {
            if (!(MoldingEntities.ReadMark(carrier) is MoldingMark mark))
            {
                return;
            }

            bool copy = MoldingEntities.IsCopy(carrier);
            if (!((MoldingEntities.Read(_tr, carrier) ?? (copy ? Source(mark.Self) : null)) is CeilingMolding molding))
            {
                if (copy)
                {
                    MoldingEntities.Release(_tr, carrier); // khúc tách ra mà chỉ gốc không còn đọc được: nét thường của người dùng
                }

                return;
            }

            List<long> strays = _strays.TryGetValue(mark.Self, out List<long>? list) ? list : new List<long>();
            IEnumerable<long> joined = _gone.Where(g => _into.TryGetValue(g.Handle.Value, out long into) && into == carrier.Handle.Value).SelectMany(g => MoldingEntities.ReadMark(g)!.Parts);
            MoldingEdit? edit = MoldingWriter.Look(_tr, _db, carrier, molding, strays, joined);
            if (edit?.Lost == true)
            {
                MoldingWriter.LetGo(_tr, _db, carrier);
                Broken++;
                return;
            }

            bool hides = molding.IsRun && EditSync.WasRestored(_db, carrier.Handle.Value); // OOPS: lúc xóa đã trả nét thấy phía sau → che lại
            if (!hides && !MoldingEntities.Changed(carrier) && (edit is null || edit.IsQuiet(mark.Gone)))
            {
                return; // chỉ đổi màu, layer, hoặc OOPS đưa lại đủ cả
            }

            if (!copy && edit != null && edit.Extra.Count > 0 && _live.Values.Any(l => MoldingEntities.IsCopy(l) && MoldingEntities.ReadMark(l)?.Self == mark.Self))
            {
                _spare.UnionWith(edit.Extra);
                strays.AddRange(edit.Extra);
                _strays[mark.Self] = strays;
                edit.Extra.Clear();
            }

            if (copy && (molding.InRoom || molding.AwaitRoom))
            {
                MoldingRoomBinder.Rebind(molding, carrier, _rooms ??= RoomReader.All(_tr, _db).Select(r => r.Room).ToList()); // chép sang phòng khác → của phòng đó
            }

            MoldingWriter.Resync(_tr, _db, _tr.ForWriting(carrier), molding, edit, copy && Claim(carrier, molding.Id));
            Changed++;
            if (edit != null)
            {
                strays.RemoveAll(edit.Kept.Values.Contains);
            }
        }

        /// <summary>Số liệu của chỉ gốc cho khúc AutoCAD tách ra khỏi nó (BREAK, TRIM giữa mép: khúc mới chỉ có dấu, không có dữ liệu).</summary>
        private CeilingMolding? Source(long self)
        {
            if (!_sources.TryGetValue(self, out CeilingMolding? molding))
            {
                _sources[self] = molding = MoldingEntities.Read(_tr, Open(_tr, _db, self));
            }

            return molding?.Clone();
        }

        /// <summary>Bản chép được giữ mã <paramref name="id"/>: chỉ gốc đã mất (cắt rồi dán), chưa chỉ nào khác mang mã đó.</summary>
        private bool Claim(Polyline carrier, string id)
        {
            _ids ??= new HashSet<string>(MoldingEntities.Carriers(_tr, _db).Where(c => c.Id != carrier.ObjectId && !IsCopy(c.Id)).Select(c => c.Molding.Id), StringComparer.Ordinal);
            return _ids.Add(id);

            bool IsCopy(ObjectId other) => _tr.GetObject(other, OpenMode.ForRead) is Polyline line && MoldingEntities.IsCopy(line); // bản chép khác cùng lượt: chưa giữ mã nào
        }

        /// <summary>
        /// JOIN, PEDIT trên CẢ dải (bấm một nét là được cả dải): AutoCAD nối mép với nét đầu chỉ, nét lưng của chính dải ấy thành một nét lẫn lộn, dải kia có khi không bị đụng tới, mà hình vẫn
        /// còn đủ (Core <see cref="MoldingEditRules.Complete"/>) → mép về đường cũ, các dải đang chọn nối đầu nhau thành một, nét phụ xếp lại (<see cref="MoldingEditRules.Chain"/>). Chỉ nối
        /// riêng mép thì đọc theo hình mép như thường.
        /// </summary>
        private void Rejoin()
        {
            if (!MoldingEditRules.IsJoin(EditSync.LastCommand(_db)))
            {
                return;
            }

            HashSet<ObjectId> picked = MoldingPicker.TakeJoined(_db);
            IEnumerable<Polyline> carriers = picked.Where(id => !id.IsNull).Select(id => _tr.GetObject(id, OpenMode.ForRead, true)).OfType<Polyline>().Where(MoldingEntities.IsCarrier);
            var found = new List<(Polyline Line, MoldingMark Mark, MoldingPiece Piece, bool Touched)>();
            foreach (Polyline line in _gone.Concat(_live.Values).Concat(carriers).GroupBy(l => l.Handle.Value).OrderBy(g => g.Key).Select(g => g.First()))
            {
                if (!(MoldingEntities.ReadMark(line) is MoldingMark mark) || mark.Self != line.Handle.Value || !(MoldingEntities.Read(_tr, line) is CeilingMolding molding)
                    || !(PolylineShapes.ParseBulges(mark.Shape) is { Count: >= 2 } edge))
                {
                    continue;
                }

                List<MoldingPart> places = MoldingEditRules.PartsOf(molding, edge, mark.Closed);
                List<MoldingPartNow> parts = MoldingWriter.PartsNow(_tr, _db, mark.Parts).ToList();
                bool taken = line.IsErased || MoldingEntities.Changed(line), moved = parts.Any(p => !places.Any(place => MoldingEditRules.Same(place, p)));
                bool whole = picked.Contains(line.ObjectId) && mark.Parts.Select(p => Open(_tr, _db, p)).OfType<Entity>().All(p => picked.Contains(p.ObjectId) || !IsReachable(p));
                if (whole || (taken && moved))
                {
                    parts.Add(new MoldingPartNow(mark.Self, line.IsErased ? null : MoldingEntities.Bulges(line), line.Closed));
                    found.Add((line, mark, new MoldingPiece(molding, edge, mark.Closed, parts, mark.Gone), taken || moved));
                }
            }

            List<int> complete = MoldingEditRules.Complete(found.Select(f => f.Piece).ToList());
            found = complete.Select(i => found[i]).ToList();
            foreach (MoldingChain chain in MoldingEditRules.Chain(found.Select(f => f.Piece).ToList()))
            {
                (Polyline line, MoldingMark mark, MoldingPiece piece, bool touched) = found[chain.Members[0]];
                if (chain.Members.Count == 1 && !touched)
                {
                    continue; // đang chọn cùng mà không nối được với dải nào, AutoCAD cũng không đụng tới
                }

                CeilingMolding molding = piece.Molding.Clone();
                molding.Ends = chain.Ends;
                List<MoldingPartNow> parts = MoldingWriter.PartsNow(_tr, _db, chain.Members.SelectMany(i => found[i].Mark.Parts)).ToList();
                foreach (Polyline other in chain.Members.Select(i => found[i].Line))
                {
                    _gone.Remove(other);
                    _live.Remove(other.Handle.Value);
                    if (!other.IsErased && other != line)
                    {
                        _tr.ForWriting(other).Erase();
                    }
                }

                MoldingEdit edit = MoldingEditRules.Relay(molding, chain.Edge, chain.Closed, piece, mark.Gone, parts);
                MoldingWriter.Rejoin(_tr, _db, line, molding, chain, edit);
                foreach (List<long> strays in _strays.Values)
                {
                    strays.RemoveAll(edit.Kept.Values.Contains); // mép của chúng vừa mất, nay đã về
                }

                Changed++;
            }
        }

        /// <summary>Mép chỉ đã mất mà phần lớn nằm trong mép chỉ khác vừa đổi hình = hai chỉ vừa được nối làm một.</summary>
        private void FindJoined()
        {
            foreach (Polyline gone in _gone)
            {
                if (!(MoldingEntities.ReadMark(gone) is MoldingMark mark) || mark.Self != gone.Handle.Value)
                {
                    continue;
                }

                List<TPArch.Core.Geometry.BulgePoint> path = PolylineShapes.ParseBulges(mark.Shape);
                if (_live.Values.FirstOrDefault(l => MoldingEditRules.Share(MoldingEntities.Bulges(l), l.Closed, path, mark.Closed) >= Joined) is Polyline into)
                {
                    _into[gone.Handle.Value] = into.Handle.Value;
                }
            }
        }

        /// <summary>
        /// Mép chỉ đã mất: nối vào chỉ khác, hoặc người dùng xóa mép → xóa các nét theo nó. Bị tách ra (EXPLODE, đóng block…), hoặc xóa cả dải mà chừa lại vài nét (Shift + bấm bỏ chọn) →
        /// các nét ấy ở lại, thành nét thường.
        /// </summary>
        private void LetGo()
        {
            foreach (Polyline gone in _gone)
            {
                if (!(MoldingEntities.ReadMark(gone) is MoldingMark mark) || mark.Self != gone.Handle.Value)
                {
                    continue;
                }

                bool erased = EditSync.IsErase(EditSync.LastCommand(_db));
                if (erased && !_into.ContainsKey(mark.Self) && mark.Parts.Any(p => Open(_tr, _db, p)?.IsErased == true))
                {
                    foreach (Entity left in mark.Parts.Select(p => Open(_tr, _db, p)).OfType<Entity>().Where(p => !p.IsErased && IsReachable(p)).ToList())
                    {
                        MoldingEntities.Release(_tr, left);
                    }
                }

                MoldingWriter.Erased(_tr, _db, gone, !_into.ContainsKey(mark.Self) && !erased);
                Erased++;
            }
        }

        /// <summary>Người dùng chọn được nét này (layer đang mở, không khóa) — còn lại sau lệnh xóa là do họ chừa ra.</summary>
        private bool IsReachable(Entity line) => _tr.GetObject(line.LayerId, OpenMode.ForRead) is LayerTableRecord { IsOff: false, IsFrozen: false, IsLocked: false };

        /// <summary>Nét không chỉ nào nhận (chép riêng một gân, khúc lẻ của gân bị cắt) → nét thường của người dùng; nét thừa của chỉ vừa bị cắt → xóa.</summary>
        private void Leave()
        {
            foreach (long handle in _strays.Values.SelectMany(group => group))
            {
                if (Open(_tr, _db, handle) is Entity { IsErased: false } stray)
                {
                    if (_spare.Contains(handle))
                    {
                        _tr.ForWriting(stray).Erase();
                    }
                    else
                    {
                        MoldingEntities.Release(_tr, stray);
                    }
                }
            }
        }

        /// <summary>Có nét gân vừa bị sửa hoặc xóa riêng.</summary>
        private static bool IsDisturbed(Transaction tr, Database db, Polyline carrier) =>
            MoldingEntities.ReadMark(carrier) is MoldingMark mark && MoldingEntities.Read(tr, carrier) is CeilingMolding molding
            && MoldingWriter.Look(tr, db, carrier, molding) is MoldingEdit edit && !edit.IsQuiet(mark.Gone);

        /// <summary>Mép chỉ gốc còn trong bản vẽ.</summary>
        private static Polyline? Carrier(Transaction tr, Database db, long handle) =>
            Open(tr, db, handle) is Polyline { IsErased: false } line && MoldingEntities.IsCarrier(line) && !MoldingEntities.IsCopy(line) ? line : null;

        /// <summary>Đối tượng theo handle, kể cả vừa bị xóa.</summary>
        private static DBObject? Open(Transaction tr, Database db, long handle) =>
            db.TryGetObjectId(new Handle(handle), out ObjectId id) && !id.IsNull ? tr.GetObject(id, OpenMode.ForRead, true) : null;
    }
}
