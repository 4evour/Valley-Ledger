using ValleyLedger.Core;

internal static class BoxWorkspaceChecks
{
    private const long Host = 11, Player = 22;
    private static readonly string Epoch = new('1', 32), Nonce = new('2', 32), Token = new('3', 32);
    private static readonly string TargetA = new('4', 32), TargetB = new('5', 32);
    private static readonly string Before = new('a', 64), After = new('b', 64);

    private sealed class Rig
    {
        public string Local = Before;
        public bool Frozen, NativeReady;
        public int Executions, Applies, Releases;
        public string? SeenDirection, SeenToken, SeenTarget;
        public PeerTransferHost Server;
        public PeerTransferClient Client;
        public Rig()
        {
            Server = new(Epoch, _ => Before, (_, request) =>
            {
                Executions++; SeenDirection = request.Direction; SeenToken = request.Token; SeenTarget = request.Target;
                return new(After, new byte[] { 4, 8, 15 }, 2, "moved");
            });
            Server.Register(Player, Nonce);
            Client = new(Host, Epoch, Nonce, () => Local, () => { }, () => Frozen = true,
                () => { Frozen = false; Releases++; }, (_, before, after) =>
                {
                    Applies++;
                    return () => { if (!NativeReady) return false; Local = after; return true; };
                });
        }
        public PeerTransferMessage Prepare(string target = "", string direction = "withdraw", string token = "",
            int slot = -1, int amount = 2) => Client.Begin(direction, token.Length > 0 ? token : BoxWorkspaceChecks.Token,
                slot, amount, 0, target);
    }

    private static BoxRow MakeBox(string token, int items = 0, string location = "FarmHouse")
    {
        BoxItemRow[] rows = Enumerable.Range(0, items).Select(i => new BoxItemRow(
            Guid.NewGuid().ToString("N"), "(O)388", "木材", "Wood", 0, 5 + i)).ToArray();
        return new(token, location == "FarmHouse" ? "农舍" : location, location, "木箱", "蓝色", 6, 7, 36, rows.Length, rows);
    }

    private static BoxDirectoryPage MakePage(BoxDirectoryRequest request, BoxRow[] all, int index)
    {
        int pages = Math.Max(1, (all.Length + BoxDirectoryPage.PageSize - 1) / BoxDirectoryPage.PageSize);
        return new BoxDirectoryPage
        {
            Nonce = request.Nonce, Sequence = request.Sequence, Session = Epoch, Index = index, Pages = pages,
            TotalBoxes = all.Length, Boxes = all.Skip(index * BoxDirectoryPage.PageSize).Take(BoxDirectoryPage.PageSize).ToArray()
        };
    }

    public static void Register(Action<string, Action> test, Action<bool, string> check)
    {
        test("box target is validated, carried by prepare/commit and included in idempotent intent", () =>
        {
            Rig r = new();
            PeerTransferMessage prepare = r.Prepare(TargetA);
            PeerTransferMessage reply = r.Server.Receive(Player, prepare, 1).Single();
            check(reply.Kind == "prepared" && reply.Target == TargetA, "prepare reply lost the target token");
            PeerTransferMessage different = prepare.Copy(); different.Target = TargetB;
            check(r.Server.Receive(Player, different, 2).Count == 0, "same sequence with a different target was accepted");
            PeerTransferMessage duplicate = r.Server.Receive(Player, prepare.Copy(), 3).Single();
            check(duplicate.Kind == "prepared" && duplicate.Ticket == reply.Ticket && r.Executions == 0,
                "identical retry did not reuse the prepared intent");
            PeerTransferMessage commit = r.Client.Receive(Host, reply, 4)!;
            check(commit.Kind == "commit" && commit.Target == TargetA, "commit lost the target token");
            PeerTransferMessage result = r.Server.Receive(Player, commit, 5).Single();
            check(result.Kind == "result" && result.Target == TargetA && result.Moved == 2
                && r.SeenDirection == "withdraw" && r.SeenToken == Token && r.SeenTarget == TargetA && r.Executions == 1,
                "backend did not receive the exact target intent");
        });

        test("protocol version 1 or mismatched target replies cannot enter the target protocol", () =>
        {
            Rig r = new();
            PeerTransferMessage prepare = r.Prepare(TargetA);
            PeerTransferMessage old = prepare.Copy(); old.Protocol = 1;
            check(r.Server.Receive(Player, old, 1).Count == 0 && r.Executions == 0, "old protocol prepare was accepted");
            PeerTransferMessage reply = r.Server.Receive(Player, prepare, 2).Single();
            PeerTransferMessage wrongTarget = reply.Copy(); wrongTarget.Target = TargetB;
            check(r.Client.Receive(Host, wrongTarget, 3) is null && r.Client.State == "preparing",
                "client accepted a prepared reply for another target");
            PeerTransferMessage commit = r.Client.Receive(Host, reply, 4)!;
            PeerTransferMessage result = r.Server.Receive(Player, commit, 5).Single();
            PeerTransferMessage oldResult = result.Copy(); oldResult.Protocol = 1;
            check(r.Client.Receive(Host, oldResult, 6) is null && r.Client.State == "committed" && r.Applies == 0,
                "old protocol result was parsed");
            r.Client.Receive(Host, result, 7);
            check(r.Client.State == "applying" && r.Frozen, "valid target result did not reach native apply");
            check(!PeerTransferWire.Operation(new PeerTransferMessage
            {
                Before = Before, Direction = "deposit", Slot = 0, Amount = 1, Target = "not-a-token"
            }), "invalid target token passed wire validation");
            check(PeerTransferWire.Operation(new PeerTransferMessage
            {
                Before = Before, Direction = "deposit", Slot = 0, Amount = 1, Target = TargetA
            }), "valid target deposit intent was rejected");
        });

        test("box directory pages assemble out of order and fail closed on conflicts and malformed rows", () =>
        {
            BoxDirectoryInbox inbox = new(); inbox.Begin(Host);
            BoxDirectoryRequest request = inbox.Request(0);
            BoxRow[] all = Enumerable.Range(0, 20).Select(_ => MakeBox(Guid.NewGuid().ToString("N"), 2)).ToArray();
            BoxDirectoryPage page0 = MakePage(request, all, 0), page1 = MakePage(request, all, 1);
            check(all.Length == 20 && page0.Boxes.Length == 16 && page1.Boxes.Length == 4, "fixture pages wrong");
            check(inbox.Accept(Host, page1, 1) == BoxDirectoryResult.Partial, "last page was not partial");
            check(inbox.Accept(Host, page1, 2) == BoxDirectoryResult.Partial, "duplicate page was not idempotent");
            check(inbox.Accept(Host, page0, 3) == BoxDirectoryResult.Completed, "directory did not complete");
            check(inbox.Boxes.Count == 20 && inbox.Boxes[0].Token == all[0].Token && inbox.Boxes[19].Token == all[19].Token,
                "complete directory lost order or rows");

            BoxDirectoryInbox conflicting = new(); conflicting.Begin(Host);
            request = conflicting.Request(0);
            all = Enumerable.Range(0, 20).Select(_ => MakeBox(Guid.NewGuid().ToString("N"))).ToArray();
            page0 = MakePage(request, all, 0);
            check(conflicting.Accept(Host, page0, 1) == BoxDirectoryResult.Partial, "first page not partial");
            BoxDirectoryPage changed = MakePage(request, all, 0);
            changed.Boxes[0] = MakeBox(Guid.NewGuid().ToString("N"), 1);
            check(conflicting.Accept(Host, changed, 2) == BoxDirectoryResult.Rejected && conflicting.Error == "conflicting-page",
                "conflicting duplicate page accepted");

            BoxDirectoryInbox duplicate = new(); duplicate.Begin(Host);
            request = duplicate.Request(0);
            all = Enumerable.Range(0, 20).Select(_ => MakeBox(Guid.NewGuid().ToString("N"))).ToArray();
            BoxDirectoryPage dupPage1 = MakePage(request, all, 1);
            dupPage1.Boxes[^1] = MakeBox(all[0].Token);
            check(duplicate.Accept(Host, MakePage(request, all, 0), 1) == BoxDirectoryResult.Partial, "first page not partial");
            check(duplicate.Accept(Host, dupPage1, 2) == BoxDirectoryResult.Rejected && duplicate.Error == "duplicate-token",
                "duplicate box token across pages accepted");

            Action<BoxDirectoryPage>[] corruptions =
            {
                p => p.Protocol = 2, p => p.Session = "bad", p => p.TotalBoxes = 513, p => p.Index = 1,
                p => p.Pages = 2, p => p.Boxes = null!, p => p.Boxes[0] = p.Boxes[0] with { Token = "bad" },
                p => p.Boxes[0] = p.Boxes[0] with { Used = 2 }, p => p.Boxes[0] = p.Boxes[0] with { Capacity = 0 },
                p => p.Boxes[0] = p.Boxes[0] with { Items = new[] { new BoxItemRow(Guid.NewGuid().ToString("N"), "", "x", "x", 0, 1) } }
            };
            foreach (Action<BoxDirectoryPage> corrupt in corruptions)
            {
                BoxDirectoryInbox bad = new(); bad.Begin(Host);
                BoxDirectoryRequest badRequest = bad.Request(0);
                BoxRow[] rows = { MakeBox(Guid.NewGuid().ToString("N"), 1) };
                BoxDirectoryPage page = MakePage(badRequest, rows, 0);
                corrupt(page);
                check(bad.Accept(Host, page, 100) == BoxDirectoryResult.Rejected, "malformed box directory page was accepted");
            }

            BoxDirectoryInbox empty = new(); empty.Begin(Host);
            BoxDirectoryRequest emptyRequest = empty.Request(0);
            BoxDirectoryPage emptyPage = MakePage(emptyRequest, Array.Empty<BoxRow>(), 0);
            check(empty.Accept(Host, emptyPage, 1) == BoxDirectoryResult.Completed && empty.Boxes.Count == 0,
                "an empty world directory was rejected");
            BoxDirectoryInbox timeout = new(); timeout.Begin(Host); timeout.Request(0);
            check(timeout.Tick(10001) && !timeout.Pending && timeout.Error == "timeout", "directory timeout did not reject");
        });

        test("transfer narratives name every actual box and never hide a partial or rejected target", () =>
        {
            string auto = TransferNarrative.Describe(true, "", 1200, 1200, TransferEnd.Completed, 0, 0,
                new[] { ("农舍 · 蓝色木箱", 950), ("棚屋 · 黄色大木箱", 250) });
            check(auto == "跨箱取出 1200/1200 件：农舍 · 蓝色木箱 950 件、棚屋 · 黄色大木箱 250 件。",
                "auto withdrawal narrative wrong: " + auto);
            string autoPartial = TransferNarrative.Describe(false, "", 100, 49, TransferEnd.Completed, 0, 0,
                new[] { ("农舍 · 蓝色木箱", 49) });
            check(autoPartial.Contains("跨箱存入 49/100 件") && autoPartial.Contains("蓝色木箱 49 件") && autoPartial.Contains("其余 51 件留在背包"),
                "partial auto deposit narrative wrong: " + autoPartial);
            string boxPartial = TransferNarrative.Describe(false, "农舍 · 蓝色木箱", 120, 49, TransferEnd.Completed, 0, 0,
                Array.Empty<(string, int)>());
            check(boxPartial == "已向 农舍 · 蓝色木箱 存入 49/120 件；其余 71 件留在背包，未转存其他箱子。",
                "per-box partial deposit narrative wrong: " + boxPartial);
            string boxWithdraw = TransferNarrative.Describe(true, "农舍 · 蓝色木箱", 100, 30, TransferEnd.Completed, 0, 0,
                Array.Empty<(string, int)>());
            check(boxWithdraw == "已从 农舍 · 蓝色木箱 取出 30/100 件到背包；其余 70 件仍留在该箱，未从其他箱子补。",
                "per-box partial withdraw narrative wrong: " + boxWithdraw);
            string stale = TransferNarrative.Describe(true, "农舍 · 蓝色木箱", 50, 0, TransferEnd.Completed, 0, 1,
                Array.Empty<(string, int)>());
            check(stale.Contains("目标箱子已变化或不可用") && stale.Contains("未从其他箱子补"), "stale target narrative wrong: " + stale);
            var many = Enumerable.Range(0, 30).Select(i => ($"很长很长的农场地点名称{i} · 蓝色大木箱", 900)).ToArray();
            string clamped = TransferNarrative.Describe(true, "", 27000, 27000, TransferEnd.Completed, 0, 0, many);
            check(clamped.Length <= PeerTransferWire.MaximumDetail && clamped.Contains("等 ") && clamped.EndsWith("。"),
                "long auto narrative was not bounded or omitted its summary");
            check(BoxNaming.Descriptor("木箱", "") == "原木色木箱" && BoxNaming.Descriptor("石箱", "") == "石箱"
                && BoxNaming.Descriptor("大木箱", "黄色") == "黄色大木箱", "box descriptor changed");
        });
    }
}
