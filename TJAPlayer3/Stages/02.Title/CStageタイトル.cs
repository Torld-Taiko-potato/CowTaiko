using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using SlimDX.DirectInput;
using FDK;
using TJAPlayer3.Common;

namespace TJAPlayer3
{
    // DonkatsuBeat: attract demo -> player-entry menu (wooden plaque style,
    // drawn in code; no external assets). Kept inside the title stage so the
    // legacy stage transitions (GAMESTART / CONFIG / EXIT) and the
    // background song-enumeration trigger (title after startup) stay intact.
    // First activation (from startup) shows the demo; don / ka / Enter goes
    // to entry. Entry idle for 60s returns to the demo (attract loop).
    internal class CStageタイトル : CStage
    {
        public CStageタイトル()
        {
            base.eステージID = CStage.Eステージ.タイトル;
            base.b活性化してない = true;
            base.list子Activities.Add(this.actFIfromSetup = new CActFIFOWhite());
            base.list子Activities.Add(this.actFI = new CActFIFOWhite());
            base.list子Activities.Add(this.actFO = new CActFIFOWhite());
        }

        private static readonly string[] Items =
        {
            "演奏ゲーム", "AIバトル演奏", "オンラインバトル",
            "演奏バトル", "特訓モード", "ゲーム設定"
        };
        private static readonly string[] Descriptions =
        {
            "好きな曲やむずかしさをえらんであそべるよ！",
            "AIと対戦しながら演奏できるよ！",
            "ネットの相手と対戦できるよ！",
            "友達とスコアを競えるよ！",
            "苦手なところを練習できるよ！",
            "音やキーの設定を変えられるよ！"
        };
        private static readonly bool[] IsNew = { false, true, false, true, false, false };
        private static readonly bool[] OnePlayer = { false, true, false, true, true, false };

        public override void On活性化()
        {
            Trace.TraceInformation("タイトルステージを活性化します。");
            Trace.Indent();
            try
            {
                this.n現在のカーソル行 = 0;
                this.dt開始時刻 = DateTime.Now;
                this.dt未実装表示期限 = DateTime.MinValue;
                if (this.b初回活性化)
                {
                    // Startup: demo first, entry on don / ka / Enter.
                    this.b初回活性化 = false;
                    StartDemo();
                }
                else
                {
                    // Returning from config / song select: straight to entry.
                    this.bデモ中 = false;
                }
                base.On活性化();
            }
            finally
            {
                Trace.TraceInformation("タイトルステージの活性化を完了しました。");
                Trace.Unindent();
            }
        }

        public override void On非活性化()
        {
            Trace.TraceInformation("タイトルステージを非活性化します。");
            StopDemoPreview();
            base.On非活性化();
        }

        public override void OnManagedリソースの作成()
        {
            if (base.b活性化してない) return;
            try
            {
                CreateEntryTextures();
                using (var bmp = DrawMessage("まだ実装してないよ"))
                    this.txMessage = new CTexture(TJAPlayer3.app.Device, bmp, TJAPlayer3.TextureFormat);
            }
            catch (Exception e)
            {
                Trace.TraceError("エントリー画面テクスチャの生成に失敗しました。");
                Trace.TraceError(e.ToString());
                this.txEntry = null;
            }
            base.OnManagedリソースの作成();
        }

        private void CreateEntryTextures()
        {
            if (this.txEntry != null)
                for (int i = 0; i < this.txEntry.Length; i++)
                    TJAPlayer3.t安全にDisposeする(ref this.txEntry[i]);
            this.txEntry = new CTexture[Items.Length];
            for (int i = 0; i < Items.Length; i++)
            {
                using (var bmp = DrawEntry(i))
                    this.txEntry[i] = new CTexture(TJAPlayer3.app.Device, bmp, TJAPlayer3.TextureFormat);
            }
        }

        public override void OnManagedリソースの解放()
        {
            if (this.txEntry != null)
                for (int i = 0; i < this.txEntry.Length; i++)
                    TJAPlayer3.t安全にDisposeする(ref this.txEntry[i]);
            this.txEntry = null;
            TJAPlayer3.t安全にDisposeする(ref this.txMessage);
            TJAPlayer3.t安全にDisposeする(ref this.txDemoStart);
            StopDemoPreview();
            ClearDemoTextures();
            foreach (var kv in this.txNumbers)
            {
                var tx = kv.Value;
                TJAPlayer3.t安全にDisposeする(ref tx);
            }
            this.txNumbers.Clear();
            base.OnManagedリソースの解放();
        }

        public override int On進行描画()
        {
            if (base.b活性化してない) return 0;

            if (base.b初めての進行描画)
            {
                if (TJAPlayer3.r直前のステージ == TJAPlayer3.stage起動)
                {
                    this.actFIfromSetup.tフェードイン開始();
                    base.eフェーズID = CStage.Eフェーズ.タイトル_起動画面からのフェードイン;
                }
                else
                {
                    this.actFI.tフェードイン開始();
                    base.eフェーズID = CStage.Eフェーズ.共通_フェードイン;
                }
                this.dt開始時刻 = DateTime.Now;
                base.b初めての進行描画 = false;
            }

            if (base.eフェーズID == CStage.Eフェーズ.共通_通常状態)
            {
                if (TJAPlayer3.Input管理.Keyboard.bキーが押された((int)Key.Escape))
                    return (int)E戻り値.EXIT;

                // DonkatsuBeat: F9 toggles Color / Nijiiro cabinet presentation.
                if (TJAPlayer3.Input管理.Keyboard.bキーが押された((int)Key.F9))
                {
                    CCabinet.Toggle();
                    TJAPlayer3.Skin.sound変更音.t再生する();
                    this.dt開始時刻 = DateTime.Now;
                    ClearDemoTextures();
                    try { CreateEntryTextures(); }
                    catch (Exception e) { Trace.TraceError(e.ToString()); this.txEntry = null; }
                }

                // CowTaiko: F10 cycles Creative / ESE / Official mode.
                if (TJAPlayer3.Input管理.Keyboard.bキーが押された((int)Key.F10))
                {
                    CMode.Next();
                    TJAPlayer3.Skin.sound変更音.t再生する();
                    this.dt開始時刻 = DateTime.Now;
                }

                if (this.bデモ中)
                {
                    // Demo (attract): don / ka / Enter -> player entry.
                    if (IsDonPressed() || IsKaPressed()
                        || TJAPlayer3.Pad.b押されたDGB(Eパッド.Decide)
                        || TJAPlayer3.Input管理.Keyboard.bキーが押された((int)Key.Return))
                    {
                        TJAPlayer3.Skin.sound決定音.t再生する();
                        StopDemoPreview();
                        this.bデモ中 = false;
                        this.n現在のカーソル行 = 0;
                        this.dt開始時刻 = DateTime.Now;
                    }
                }
                else
                {
                // Entry: ka left/right (Config LeftBlue/RightBlue) or arrows
                // move, don (LeftRed/RightRed) or Enter decides. Same pads as
                // song select. Legacy drum pads kept as fallback.
                if (TJAPlayer3.Input管理.Keyboard.bキーが押された((int)Key.LeftArrow)
                    || TJAPlayer3.Input管理.Keyboard.bキーが押された((int)Key.UpArrow)
                    || TJAPlayer3.Pad.b押された(E楽器パート.DRUMS, Eパッド.LBlue)
                    || TJAPlayer3.Pad.b押された(E楽器パート.DRUMS, Eパッド.SD))
                    Move(-1);
                if (TJAPlayer3.Input管理.Keyboard.bキーが押された((int)Key.RightArrow)
                    || TJAPlayer3.Input管理.Keyboard.bキーが押された((int)Key.DownArrow)
                    || TJAPlayer3.Pad.b押された(E楽器パート.DRUMS, Eパッド.RBlue)
                    || TJAPlayer3.Pad.b押された(E楽器パート.DRUMS, Eパッド.LT))
                    Move(+1);

                bool decide = IsDonPressed()
                    || TJAPlayer3.Pad.b押されたDGB(Eパッド.CY)
                    || TJAPlayer3.Pad.b押された(E楽器パート.DRUMS, Eパッド.RD)
                    || TJAPlayer3.Pad.b押された(E楽器パート.DRUMS, Eパッド.LC)
                    || (TJAPlayer3.ConfigIni.bEnterがキー割り当てのどこにも使用されていない
                        && TJAPlayer3.Input管理.Keyboard.bキーが押された((int)Key.Return));
                if (decide)
                {
                    if (this.n現在のカーソル行 == 0 || this.n現在のカーソル行 == Items.Length - 1)
                    {
                        if (this.n現在のカーソル行 == 0 && TJAPlayer3.Skin.soundゲーム開始音.b読み込み成功)
                            TJAPlayer3.Skin.soundゲーム開始音.t再生する();
                        else
                            TJAPlayer3.Skin.sound決定音.t再生する();
                        this.actFO.tフェードアウト開始();
                        base.eフェーズID = CStage.Eフェーズ.共通_フェードアウト;
                    }
                    else
                    {
                        TJAPlayer3.Skin.sound決定音.t再生する();
                        this.dt未実装表示期限 = DateTime.Now.AddSeconds(2);
                        this.dt開始時刻 = DateTime.Now;
                    }
                }
                else if ((DateTime.Now - this.dt開始時刻).TotalSeconds >= 60)
                {
                    // Entry idle: back to the attract demo.
                    StartDemo();
                }
                }
            }

            // Draw
            if (this.bデモ中)
            {
                UpdateDemoPreview();
                DrawDemo();
            }
            else
            {
                if (this.txEntry != null && this.txEntry[this.n現在のカーソル行] != null)
                    this.txEntry[this.n現在のカーソル行].t2D描画(TJAPlayer3.app.Device, 0, 0);
                else
                    TJAPlayer3.Tx.Title_Background?.t2D描画(TJAPlayer3.app.Device, 0, 0);

                DrawTimer();
                try { TJAPlayer3.act文字コンソール.tPrint(8, 8, C文字コンソール.Eフォント種別.白,
                    "MODE:" + CMode.AsciiName(CMode.Current) + " [F10]  DAN: select screen [F11]"); } catch { }
                if (this.txMessage != null && DateTime.Now < this.dt未実装表示期限)
                    this.txMessage.t2D描画(TJAPlayer3.app.Device, 440, 300);
            }

            switch (base.eフェーズID)
            {
                case CStage.Eフェーズ.共通_フェードイン:
                    if (this.actFI.On進行描画() != 0)
                    {
                        TJAPlayer3.Skin.soundタイトル音.t再生する();
                        base.eフェーズID = CStage.Eフェーズ.共通_通常状態;
                    }
                    break;
                case CStage.Eフェーズ.共通_フェードアウト:
                    if (this.actFO.On進行描画() == 0) break;
                    base.eフェーズID = CStage.Eフェーズ.共通_終了状態;
                    return this.n現在のカーソル行 == 0
                        ? (int)E戻り値.GAMESTART
                        : (int)E戻り値.CONFIG;
                case CStage.Eフェーズ.タイトル_起動画面からのフェードイン:
                    if (this.actFIfromSetup.On進行描画() != 0)
                    {
                        TJAPlayer3.Skin.soundタイトル音.t再生する();
                        base.eフェーズID = CStage.Eフェーズ.共通_通常状態;
                    }
                    break;
            }
            return 0;
        }

        public enum E戻り値
        {
            継続 = 0,
            GAMESTART,
            CONFIG,
            EXIT
        }

        private void Move(int dir)
        {
            int next = this.n現在のカーソル行 + dir;
            if (next < 0 || next >= Items.Length)
            {
                // Nijiiro: menu wraps around. Color: stops at both ends.
                if (!CCabinet.IsNijiiro) return;
                next = (next + Items.Length) % Items.Length;
            }
            TJAPlayer3.Skin.soundカーソル移動音.t再生する();
            this.n現在のカーソル行 = next;
            this.dt開始時刻 = DateTime.Now;
        }

        // Don (face) pads from Config: LeftRed / RightRed.
        private static bool IsDonPressed()
        {
            return TJAPlayer3.Pad.b押された(E楽器パート.DRUMS, Eパッド.LRed)
                || TJAPlayer3.Pad.b押された(E楽器パート.DRUMS, Eパッド.RRed);
        }

        // Ka (rim) pads from Config: LeftBlue / RightBlue.
        private static bool IsKaPressed()
        {
            return TJAPlayer3.Pad.b押された(E楽器パート.DRUMS, Eパッド.LBlue)
                || TJAPlayer3.Pad.b押された(E楽器パート.DRUMS, Eパッド.RBlue);
        }

        private void StartDemo()
        {
            this.bデモ中 = true;
            this.dtデモ開始時刻 = DateTime.Now;
            StopDemoPreview();
            // Demo songs come only from DonkatsuBeat\demo-songs.json.
            // No JSON (or no usable entries) -> no cards, no preview.
            this.demoSongs = CDemoSongSet.Load(ResolveDemoSongByTitle);
            this.listデモ曲.Clear();
            this.listデモ曲.AddRange(this.demoSongs.Songs);
            ShuffleDemoSongs();
            this.nデモ現在曲 = 0;
            this.dtデモ曲開始時刻 = DateTime.Now;
            this.bデモプレビュー試行済み = false;
            ClearDemoTextures();
        }

        private void ShuffleDemoSongs()
        {
            var rnd = new Random();
            for (int i = this.listデモ曲.Count - 1; i > 0; i--)
            {
                int j = rnd.Next(i + 1);
                var tmp = this.listデモ曲[i];
                this.listデモ曲[i] = this.listデモ曲[j];
                this.listデモ曲[j] = tmp;
            }
        }

        // Title-only JSON entries are matched against the enumerated
        // song list (exact title first, then substring).
        private CDemoSong ResolveDemoSongByTitle(string title)
        {
            try
            {
                var root = TJAPlayer3.Songs管理?.list曲ルート;
                if (root == null) return null;
                C曲リストノード partial = null;
                foreach (var node in root)
                {
                    var found = FindDemoNode(node, title, 0, ref partial);
                    if (found != null) return DemoSongFromNode(found);
                }
                return partial != null ? DemoSongFromNode(partial) : null;
            }
            catch (Exception e)
            {
                Trace.TraceError(e.ToString());
                return null;
            }
        }

        private C曲リストノード FindDemoNode(C曲リストノード node,
            string title, int depth, ref C曲リストノード partial)
        {
            if (node == null || depth > 8) return null;
            if (node.eノード種別 == C曲リストノード.Eノード種別.SCORE
                && !string.IsNullOrEmpty(node.strタイトル))
            {
                if (string.Equals(node.strタイトル, title,
                    StringComparison.OrdinalIgnoreCase))
                    return node;
                if (partial == null && node.strタイトル.IndexOf(title,
                    StringComparison.OrdinalIgnoreCase) >= 0)
                    partial = node;
            }
            if (node.list子リスト != null)
                foreach (var child in node.list子リスト)
                {
                    var found = FindDemoNode(child, title, depth + 1,
                        ref partial);
                    if (found != null) return found;
                }
            return null;
        }

        private static CDemoSong DemoSongFromNode(C曲リストノード node)
        {
            var song = new CDemoSong
            {
                Title = node.strタイトル,
                Subtitle = node.strサブタイトル,
                Genre = node.strジャンル
            };
            if (node.arスコア != null)
                foreach (var score in node.arスコア)
                {
                    if (score == null) continue;
                    song.ChartPath = score.ファイル情報.ファイルの絶対パス;
                    if (!string.IsNullOrEmpty(score.譜面情報.strBGMファイル名))
                        song.AudioPath =
                            score.ファイル情報.フォルダの絶対パス
                            + score.譜面情報.strBGMファイル名;
                    song.DemoStartMs = score.譜面情報.nデモBGMオフセット;
                    break;
                }
            return song;
        }

        private CDemoSong CurrentDemoSong =>
            this.listデモ曲.Count == 0 ? null
            : this.listデモ曲[this.nデモ現在曲 % this.listデモ曲.Count];

        // Advance to the next shuffled demo song every SecondsPerSong,
        // playing its preview from DEMOSTART. Silent when the JSON
        // specified no songs.
        private void UpdateDemoPreview()
        {
            if (this.listデモ曲.Count == 0) return;
            double seconds = this.demoSongs != null
                ? this.demoSongs.SecondsPerSong : 12.0;
            if ((DateTime.Now - this.dtデモ曲開始時刻).TotalSeconds >= seconds)
            {
                this.nデモ現在曲++;
                if (this.nデモ現在曲 >= this.listデモ曲.Count)
                {
                    var last = CurrentDemoSong;
                    ShuffleDemoSongs();
                    // Avoid the same song twice in a row across reshuffles.
                    if (this.listデモ曲.Count > 1
                        && this.listデモ曲[0] == last)
                    {
                        var tmp = this.listデモ曲[0];
                        this.listデモ曲[0] = this.listデモ曲[1];
                        this.listデモ曲[1] = tmp;
                    }
                    this.nデモ現在曲 = 0;
                }
                this.dtデモ曲開始時刻 = DateTime.Now;
                this.bデモプレビュー試行済み = false;
                StopDemoPreview();
                ClearDemoTextures();
            }
            if (this.soundデモプレビュー == null
                && !this.bデモプレビュー試行済み)
                StartDemoPreview();
        }

        private void StartDemoPreview()
        {
            this.bデモプレビュー試行済み = true;
            var song = CurrentDemoSong;
            if (song == null || string.IsNullOrEmpty(song.AudioPath)
                || TJAPlayer3.Sound管理 == null)
                return;
            try
            {
                this.soundデモプレビュー =
                    TJAPlayer3.Sound管理.tサウンドを生成する(
                        song.AudioPath, ESoundGroup.SongPreview);
                if (this.soundデモプレビュー == null) return;
                this.soundデモプレビュー.t再生を開始する(true);
                if (song.DemoStartMs > 0)
                    this.soundデモプレビュー.t再生位置を変更する(
                        song.DemoStartMs);
                Trace.TraceInformation(
                    "デモプレビューを再生します。({0} / {1}ms)",
                    song.Title, song.DemoStartMs);
            }
            catch (Exception e)
            {
                Trace.TraceError("デモプレビューの再生に失敗しました。");
                Trace.TraceError(e.ToString());
                StopDemoPreview();
            }
        }

        private void StopDemoPreview()
        {
            if (this.soundデモプレビュー == null) return;
            try
            {
                this.soundデモプレビュー.t再生を停止する();
                TJAPlayer3.Sound管理?.tサウンドを破棄する(
                    this.soundデモプレビュー);
            }
            catch (Exception e)
            {
                Trace.TraceError(e.ToString());
            }
            this.soundデモプレビュー = null;
        }

        private void ClearDemoTextures()
        {
            foreach (var kv in this.txDemoPages)
            {
                var tx = kv.Value;
                TJAPlayer3.t安全にDisposeする(ref tx);
            }
            this.txDemoPages.Clear();
        }

        private void DrawDemo()
        {
            const int perPage = 5;
            int page = this.listデモ曲.Count == 0 ? 0
                : this.nデモ現在曲 % this.listデモ曲.Count;

            CTexture tx;
            if (!this.txDemoPages.TryGetValue(page, out tx))
            {
                try
                {
                    using (var bmp = DrawDemoPage(page, perPage))
                        tx = new CTexture(TJAPlayer3.app.Device, bmp, TJAPlayer3.TextureFormat);
                }
                catch (Exception e)
                {
                    Trace.TraceError(e.ToString());
                    tx = null;
                }
                this.txDemoPages[page] = tx;
            }
            if (tx != null)
                tx.t2D描画(TJAPlayer3.app.Device, 0, 0);
            else
                TJAPlayer3.Tx.Title_Background?.t2D描画(TJAPlayer3.app.Device, 0, 0);

            // Blinking start prompt.
            if (this.txDemoStart == null)
            {
                try
                {
                    using (var bmp = DrawMessageWide("ドン！とたたいてスタート"))
                        this.txDemoStart = new CTexture(TJAPlayer3.app.Device, bmp, TJAPlayer3.TextureFormat);
                }
                catch { this.txDemoStart = null; }
            }
            double blink = (DateTime.Now - this.dtデモ開始時刻).TotalSeconds % 1.2;
            if (this.txDemoStart != null && blink < 0.8)
                this.txDemoStart.t2D描画(TJAPlayer3.app.Device, 260, 596);
        }

        private Bitmap DrawDemoPage(int page, int perPage)
        {
            var bmp = new Bitmap(1280, 720);
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias;

                bool nijiiro = CCabinet.IsNijiiro;
                // Nijiiro: temporary TaikoOne skin images
                // (CNijiiroTempImages); code-drawn fallback.
                bool imageBg = nijiiro
                    && CNijiiroTempImages.TryDrawEntryBackground(g);
                if (!imageBg)
                {
                using (var grad = new LinearGradientBrush(
                    new Rectangle(0, 0, 1280, 720),
                    CCabinet.EntryBgTop, CCabinet.EntryBgBottom, 90f))
                    g.FillRectangle(grad, 0, 0, 1280, 720);
                if (nijiiro)
                {
                    Color[] rainbow =
                    {
                        Color.FromArgb(160, 255, 80, 80), Color.FromArgb(160, 255, 160, 60),
                        Color.FromArgb(160, 255, 230, 80), Color.FromArgb(160, 120, 220, 120),
                        Color.FromArgb(160, 90, 180, 255), Color.FromArgb(160, 170, 120, 255)
                    };
                    for (int i = 0; i < rainbow.Length; i++)
                        using (var pen = new Pen(rainbow[i], 26))
                            g.DrawArc(pen, 140 - i * 28, -430 - i * 28, 1000 + i * 56, 1000 + i * 56, 15, 150);
                }
                g.FillRectangle(new SolidBrush(CCabinet.EntryGround), 0, 615, 1280, 105);
                }

                DrawOutlined(g, "DonkatsuBeat", 28, 14, 64f,
                    Color.White, CCabinet.HeaderOutline);
                DrawOutlined(g, "デモ画面", 30, 92, 36f,
                    Color.White, CCabinet.HeaderOutline);
                DrawOutlined(g, CCabinet.DisplayName + " [F9]", 930, 26, 34f,
                    Color.White, CCabinet.HeaderOutline);
                // No JSON-specified songs: no cards at all (and no
                // preview). The demo background / start prompt remain.
                if (this.listデモ曲.Count > 0)
                {
                    DrawOutlined(g, "おすすめ曲", 880, 92, 36f,
                        Color.White, CCabinet.HeaderOutline);

                    // Playing song as the big card, next shuffled songs
                    // as smaller "also" cards below it.
                    for (int i = 0; i < perPage
                        && i < this.listデモ曲.Count; i++)
                    {
                        var song = this.listデモ曲[
                            (page + i) % this.listデモ曲.Count];
                        bool main = i == 0;
                        var card = main
                            ? new Rectangle(140, 150, 1000, 104)
                            : new Rectangle(140, 268 + (i - 1) * 80, 1000, 68);
                        using (var path = Rounded(card, 18))
                        {
                            g.FillPath(new SolidBrush(main
                                ? Color.FromArgb(245, 255, 246, 200)
                                : Color.FromArgb(235, 255, 255, 255)), path);
                            g.DrawPath(new Pen(CCabinet.PlaqueBorder,
                                main ? 6 : 4), path);
                        }
                        int icon = main ? 56 : 40;
                        g.FillEllipse(new SolidBrush(Color.FromArgb(255, 70, 60)),
                            card.X + 18, card.Y + (card.Height - icon) / 2,
                            icon, icon);
                        g.FillEllipse(new SolidBrush(Color.FromArgb(120, 220, 255)),
                            card.X + 18 + icon / 4,
                            card.Y + (card.Height - icon) / 2 + icon / 4,
                            icon / 2, icon / 2);
                        if (!string.IsNullOrEmpty(song.Genre))
                            DrawFitted(g, song.Genre, card.X + 92,
                                card.Y + 8, main ? 26f : 22f, 860, Color.Gray);
                        DrawFitted(g, song.Title, card.X + 92,
                            string.IsNullOrEmpty(song.Genre)
                                ? card.Y + (main ? 26 : 12)
                                : card.Y + (main ? 38 : 30),
                            main ? 48f : 36f, 860, Color.Black);
                        if (main && !string.IsNullOrEmpty(song.Subtitle))
                            DrawFitted(g, song.Subtitle, card.X + 92,
                                card.Y + 76, 22f, 860, Color.Gray);
                    }
                }

                // Bottom guide bar
                g.FillRectangle(new SolidBrush(CCabinet.GuideBar), 0, 618, 1280, 52);
                DrawOutlined(g, "面（ドン）／フチ（カッ）／Enterでエントリー",
                    300, 626, 30f, Color.White, Color.Black);
                DrawOutlined(g, "フリープレイ", 560, 678, 28f, Color.White, Color.Black);
            }
            return bmp;
        }

        private static void DrawFitted(Graphics g, string text, int x, int y,
            float size, int maxWidth, Color fore)
        {
            float s = size;
            while (s > 18f)
            {
                using (var f = new Font(FontUtilities.FallbackFontName, s, FontStyle.Bold, GraphicsUnit.Pixel))
                {
                    if (g.MeasureString(text, f).Width <= maxWidth) break;
                }
                s -= 2f;
            }
            using (var f = new Font(FontUtilities.FallbackFontName, s, FontStyle.Bold, GraphicsUnit.Pixel))
            using (var fb = new SolidBrush(fore))
                g.DrawString(text, f, fb, x, y);
        }

        private static Bitmap DrawMessageWide(string text)
        {
            var bmp = new Bitmap(760, 100);
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Color.FromArgb(220, 200, 30, 35));
                g.DrawRectangle(new Pen(Color.White, 4), 2, 2, 756, 96);
                using (var f = new Font(FontUtilities.FallbackFontName, 52f, FontStyle.Bold, GraphicsUnit.Pixel))
                {
                    var sz = g.MeasureString(text, f);
                    g.DrawString(text, f, Brushes.White, (760 - sz.Width) / 2, (100 - sz.Height) / 2);
                }
            }
            return bmp;
        }

        private void DrawTimer()
        {
            int remain = 60 - (int)(DateTime.Now - this.dt開始時刻).TotalSeconds;
            if (remain < 0) remain = 0;
            CTexture tx;
            if (!this.txNumbers.TryGetValue(remain, out tx))
            {
                try
                {
                    using (var bmp = new Bitmap(110, 110))
                    {
                        using (var g = Graphics.FromImage(bmp))
                        {
                            g.SmoothingMode = SmoothingMode.AntiAlias;
                            g.Clear(Color.Transparent);
                            g.FillEllipse(Brushes.White, 5, 5, 100, 100);
                            g.DrawEllipse(new Pen(Color.Black, 6), 5, 5, 100, 100);
                            using (var f = new Font(FontUtilities.FallbackFontName, 52f, FontStyle.Bold, GraphicsUnit.Pixel))
                            {
                                var s = remain.ToString();
                                var sz = g.MeasureString(s, f);
                                g.DrawString(s, f, Brushes.Black, (110 - sz.Width) / 2, (110 - sz.Height) / 2);
                            }
                        }
                        tx = new CTexture(TJAPlayer3.app.Device, bmp, TJAPlayer3.TextureFormat);
                    }
                }
                catch { tx = null; }
                this.txNumbers[remain] = tx;
            }
            tx?.t2D描画(TJAPlayer3.app.Device, 1155, 12);
        }

        private static Bitmap DrawMessage(string text)
        {
            var bmp = new Bitmap(400, 90);
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Color.FromArgb(220, 30, 30, 30));
                g.DrawRectangle(new Pen(Color.White, 3), 2, 2, 396, 86);
                using (var f = new Font(FontUtilities.FallbackFontName, 34f, FontStyle.Bold, GraphicsUnit.Pixel))
                {
                    var sz = g.MeasureString(text, f);
                    g.DrawString(text, f, Brushes.White, (400 - sz.Width) / 2, (90 - sz.Height) / 2);
                }
            }
            return bmp;
        }

        private static Bitmap DrawEntry(int selected)
        {
            var bmp = new Bitmap(1280, 720);
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias;

                // Background. Color: sunset festival (drawn).
                // Nijiiro: temporary TaikoOne skin images
                // (CNijiiroTempImages), code-drawn fallback.
                bool nijiiro = CCabinet.IsNijiiro;
                bool imageBg = nijiiro
                    && CNijiiroTempImages.TryDrawEntryBackground(g);
                if (!imageBg)
                {
                using (var grad = new LinearGradientBrush(
                    new Rectangle(0, 0, 1280, 720),
                    CCabinet.EntryBgTop, CCabinet.EntryBgBottom, 90f))
                    g.FillRectangle(grad, 0, 0, 1280, 720);
                if (nijiiro)
                {
                    Color[] rainbow =
                    {
                        Color.FromArgb(160, 255, 80, 80), Color.FromArgb(160, 255, 160, 60),
                        Color.FromArgb(160, 255, 230, 80), Color.FromArgb(160, 120, 220, 120),
                        Color.FromArgb(160, 90, 180, 255), Color.FromArgb(160, 170, 120, 255)
                    };
                    for (int i = 0; i < rainbow.Length; i++)
                        using (var pen = new Pen(rainbow[i], 26))
                            g.DrawArc(pen, 140 - i * 28, -430 - i * 28, 1000 + i * 56, 1000 + i * 56, 15, 150);
                }
                using (var grad2 = new LinearGradientBrush(
                    new Rectangle(0, 380, 1280, 340),
                    Color.FromArgb(0, 255, 170, 60), Color.FromArgb(120, 60, 20, 60), 90f))
                    g.FillRectangle(grad2, 0, 380, 1280, 340);
                // stall silhouettes
                var dark = new SolidBrush(Color.FromArgb(90, 40, 30, 60));
                for (int i = 0; i < 6; i++)
                {
                    int x = i * 230 - 40;
                    g.FillRectangle(dark, x, 470, 190, 150);
                    g.FillPolygon(dark, new[]
                    {
                        new Point(x - 15, 470), new Point(x + 95, 415), new Point(x + 205, 470)
                    });
                }
                g.FillRectangle(new SolidBrush(CCabinet.EntryGround), 0, 615, 1280, 105);
                }

                // Header
                DrawOutlined(g, "プレイヤーエントリー", 28, 18, 54f,
                    Color.White, CCabinet.HeaderOutline);
                DrawOutlined(g, CCabinet.DisplayName + " [F9]", 930, 26, 34f,
                    Color.White, CCabinet.HeaderOutline);

                if (nijiiro)
                {
                    // Nijiiro entry: horizontal mode bars stacked
                    // vertically (proportions/colours scaled from
                    // measured skin bars: mode bar 1000x180 red,
                    // start bar 1168x208 yellow at 1920x1080).
                    // Layout/colour only; no image files copied.
                    int barW = 760, barH = 62, barGap = 10;
                    int barX = (1280 - barW) / 2;
                    int barY = 104;
                    for (int i = 0; i < Items.Length; i++)
                    {
                        bool sel = i == selected;
                        int bw = sel ? barW + 60 : barW;
                        int bx = (1280 - bw) / 2;
                        int by = barY + i * (barH + barGap);
                        var rect = new Rectangle(bx, by, bw, barH);
                        using (var path = Rounded(rect, 18))
                        {
                            g.FillPath(new SolidBrush(sel
                                ? CCabinet.NijiiroStartBar
                                : CCabinet.NijiiroModeBar), path);
                            g.DrawPath(new Pen(Color.Black, sel ? 6 : 4), path);
                        }
                        DrawOutlined(g, Items[i], bx + 36, by + 8, 40f,
                            sel ? Color.Black : Color.White, Color.Black);
                        if (sel)
                            DrawFitted(g, Descriptions[i], bx + 380, by + 18,
                                26f, bw - 410, Color.Black);
                        if (IsNew[i])
                        {
                            g.FillEllipse(new SolidBrush(Color.FromArgb(40, 200, 60)),
                                bx + bw - 84, by - 14, 68, 52);
                            g.DrawEllipse(new Pen(Color.Black, 3),
                                bx + bw - 84, by - 14, 68, 52);
                            DrawOutlined(g, "新", bx + bw - 67, by - 8, 34f,
                                Color.White, Color.Black);
                        }
                        if (OnePlayer[i])
                        {
                            g.FillRectangle(new SolidBrush(Color.FromArgb(220, 40, 40)),
                                bx + 36, by + barH - 30, 76, 28);
                            DrawOutlined(g, "1人用", bx + 44, by + barH - 30, 22f,
                                Color.White, Color.Black);
                        }
                    }
                }
                else
                {
                // Plaques (Color cabinet)
                int selW = CCabinet.SelectedPlaqueWidth, w = 128, gap = CCabinet.PlaqueGap;
                int total = selW + w * (Items.Length - 1) + gap * (Items.Length - 1);
                int x0 = (1280 - total) / 2;
                int cx = x0;
                for (int i = 0; i < Items.Length; i++)
                {
                    bool sel = i == selected;
                    int pw = sel ? selW : w;
                    int ph = sel ? CCabinet.SelectedPlaqueHeight : 365;
                    int py = sel ? CCabinet.SelectedPlaqueY : 150;
                    DrawPlaque(g, cx, py, pw, ph, Items[i], Descriptions[i], sel, IsNew[i], OnePlayer[i]);
                    if (sel)
                    {
                        // arrow
                        g.FillPolygon(new SolidBrush(Color.FromArgb(90, 200, 255)), new[]
                        {
                            new Point(cx + pw + 2, py + ph / 2 - 26),
                            new Point(cx + pw + 2, py + ph / 2 + 26),
                            new Point(cx + pw + 34, py + ph / 2)
                        });
                    }
                    cx += pw + gap;
                }
                }

                // Bottom guide bar
                g.FillRectangle(new SolidBrush(CCabinet.GuideBar), 0, 618, 1280, 52);
                g.FillEllipse(new SolidBrush(Color.FromArgb(120, 220, 255)), 300, 630, 28, 28);
                g.FillEllipse(new SolidBrush(Color.FromArgb(255, 70, 60)), 560, 630, 28, 28);
                DrawOutlined(g, "フチでえらんで　面で決定", 340, 626, 30f, Color.White, Color.Black);

                // 1P plate
                var plate = new Rectangle(24, 640, 360, 64);
                using (var path = Rounded(plate, 16))
                {
                    g.FillPath(new SolidBrush(CCabinet.Plate), path);
                    g.DrawPath(new Pen(Color.White, 3), path);
                }
                DrawOutlined(g, "1P", 40, 650, 38f, Color.White, Color.Black);
                DrawOutlined(g, "ドンダーデビュー！", 105, 642, 20f, Color.White, Color.Black);
                DrawOutlined(g, "七段  Alis-Torld", 105, 668, 28f, Color.White, Color.Black);
                DrawOutlined(g, "フリープレイ", 560, 678, 28f, Color.White, Color.Black);
            }
            return bmp;
        }

        private static GraphicsPath Rounded(Rectangle r, int radius)
        {
            var p = new GraphicsPath();
            int d = radius * 2;
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        private static void DrawPlaque(Graphics g, int x, int y, int w, int h,
            string name, string desc, bool sel, bool isNew, bool onePlayer)
        {
            var rect = new Rectangle(x, y, w, h);
            Color top = sel ? CCabinet.PlaqueSelectedTop : CCabinet.PlaqueTop;
            Color bottom = sel ? CCabinet.PlaqueSelectedBottom : CCabinet.PlaqueBottom;
            using (var grad = new LinearGradientBrush(rect, top, bottom, 0f))
                g.FillRectangle(grad, rect);
            if (CCabinet.IsNijiiro)
            {
                // Rainbow stripe across the top of each board.
                Color[] stripe =
                {
                    Color.FromArgb(255, 80, 80), Color.FromArgb(255, 160, 60),
                    Color.FromArgb(255, 230, 80), Color.FromArgb(120, 220, 120),
                    Color.FromArgb(90, 180, 255), Color.FromArgb(170, 120, 255)
                };
                int sw = Math.Max(1, w / stripe.Length);
                for (int i = 0; i < stripe.Length; i++)
                    g.FillRectangle(new SolidBrush(stripe[i]), x + i * sw, y, i == stripe.Length - 1 ? w - i * sw : sw, 18);
            }
            g.DrawRectangle(new Pen(CCabinet.PlaqueBorder, sel ? 6 : 4), rect);
            g.DrawRectangle(new Pen(Color.FromArgb(120, 255, 255, 255), 2),
                x + 8, y + 8, w - 16, h - 16);

            if (sel)
            {
                DrawVertical(g, desc, x + 18, y + 24, 25f, Color.Black, Color.Transparent, h - 90);
                DrawVertical(g, name, x + w - 78, y + 24, 52f, Color.Black, Color.Transparent, h - 90);
            }
            else
            {
                DrawVertical(g, name, x + w / 2 - 24, y + 26, 44f, Color.White, Color.Black, h - 80);
            }

            if (isNew)
            {
                g.FillEllipse(new SolidBrush(Color.FromArgb(40, 200, 60)), x + w / 2 - 34, y - 38, 68, 52);
                g.DrawEllipse(new Pen(Color.Black, 3), x + w / 2 - 34, y - 38, 68, 52);
                DrawOutlined(g, "新", x + w / 2 - 17, y - 32, 34f, Color.White, Color.Black);
            }
            if (onePlayer)
            {
                g.FillRectangle(new SolidBrush(Color.FromArgb(220, 40, 40)), x + w / 2 - 38, y + h - 44, 76, 32);
                DrawOutlined(g, "1人用", x + w / 2 - 30, y + h - 42, 24f, Color.White, Color.Black);
            }
        }

        private static void DrawVertical(Graphics g, string text, int x, int y,
            float size, Color fore, Color outline, int maxH)
        {
            using (var f = new Font(FontUtilities.FallbackFontName, size, FontStyle.Bold, GraphicsUnit.Pixel))
            {
                float step = size * 1.08f;
                if (step * text.Length > maxH && text.Length > 0)
                    step = (float)maxH / text.Length;
                for (int i = 0; i < text.Length; i++)
                {
                    string ch = text[i].ToString();
                    float cy = y + i * step;
                    if (outline != Color.Transparent)
                    {
                        using (var ob = new SolidBrush(outline))
                            for (int dx = -2; dx <= 2; dx += 2)
                                for (int dy = -2; dy <= 2; dy += 2)
                                    if (dx != 0 || dy != 0)
                                        g.DrawString(ch, f, ob, x + dx, cy + dy);
                    }
                    using (var fb = new SolidBrush(fore))
                        g.DrawString(ch, f, fb, x, cy);
                }
            }
        }

        private static void DrawOutlined(Graphics g, string text, int x, int y,
            float size, Color fore, Color outline)
        {
            using (var f = new Font(FontUtilities.FallbackFontName, size, FontStyle.Bold, GraphicsUnit.Pixel))
            {
                using (var ob = new SolidBrush(outline))
                    for (int dx = -3; dx <= 3; dx += 3)
                        for (int dy = -3; dy <= 3; dy += 3)
                            if (dx != 0 || dy != 0)
                                g.DrawString(text, f, ob, x + dx, y + dy);
                using (var fb = new SolidBrush(fore))
                    g.DrawString(text, f, fb, x, y);
            }
        }

        private CActFIFOWhite actFI;
        private CActFIFOWhite actFIfromSetup;
        private CActFIFOWhite actFO;
        private CTexture[] txEntry;
        private CTexture txMessage;
        private CTexture txDemoStart;
        private readonly Dictionary<int, CTexture> txDemoPages = new Dictionary<int, CTexture>();
        private readonly List<CDemoSong> listデモ曲 =
            new List<CDemoSong>();
        private CDemoSongSet demoSongs;
        private int nデモ現在曲;
        private DateTime dtデモ曲開始時刻;
        private CSound soundデモプレビュー;
        private bool bデモプレビュー試行済み;
        private bool b初回活性化 = true;
        private bool bデモ中;
        private DateTime dtデモ開始時刻;
        private readonly Dictionary<int, CTexture> txNumbers = new Dictionary<int, CTexture>();
        private int n現在のカーソル行;
        private DateTime dt開始時刻;
        private DateTime dt未実装表示期限;
    }
}
