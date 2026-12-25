using System;
using System.Collections.Generic;
using System.Text;
using System.Runtime.InteropServices;
using System.Drawing;
using System.Diagnostics;
using FDK;
using TJAPlayer3.Common;

namespace TJAPlayer3
{
    internal class CStage選曲 : CStage
    {
        // プロパティ
        public int nスクロールバー相対y座標
        {
            get
            {
                if (act曲リスト != null)
                {
                    return act曲リスト.nスクロールバー相対y座標;
                }
                else
                {
                    return 0;
                }
            }
        }
        public bool bIsEnumeratingSongs
        {
            get
            {
                return act曲リスト.bIsEnumeratingSongs;
            }
            set
            {
                act曲リスト.bIsEnumeratingSongs = value;
            }
        }
        public bool bIsPlayingPremovie
        {
            get
            {
                return this.actPreimageパネル.bIsPlayingPremovie;
            }
        }
        public bool bスクロール中
        {
            get
            {
                return this.act曲リスト.bスクロール中;
            }
        }
        public int n確定された曲の難易度
        {
            get;
            private set;
        }
        public string str確定された曲のジャンル
        {
            get;
            private set;                
        }
		public Cスコア r確定されたスコア
		{
			get;
			private set;
		}
		public C曲リストノード r確定された曲 
		{
			get;
			private set;
		}
		public int n現在選択中の曲の難易度
		{
			get
			{
				return this.act曲リスト.n現在選択中の曲の現在の難易度レベル;
			}
		}
		public Cスコア r現在選択中のスコア
		{
			get
			{
				return this.act曲リスト.r現在選択中のスコア;
			}
		}
		public C曲リストノード r現在選択中の曲
		{
			get
			{
				return this.act曲リスト.r現在選択中の曲;
			}
		}

		// DonkatsuBeat: favorites / recent / search
		private CSongLists songLists;
		private bool bSearchMode;
		private string strSearchQuery = "";
		private CSongLists SongLists
		{
			get
			{
				if( this.songLists == null )
					this.songLists = new CSongLists( System.IO.Path.Combine( AppDomain.CurrentDomain.BaseDirectory, "DonkatsuBeat" ) );
				return this.songLists;
			}
		}
		private string str現在の譜面パス()
		{
			var score = this.r現在選択中のスコア;
			return ( score != null && true ) ? score.ファイル情報.ファイルの絶対パス : null;
		}
		private void t検索ジャンプ()
		{
			if( string.IsNullOrWhiteSpace( this.strSearchQuery ) ) return;
			var nodes = new List<C曲リストノード>();
			Action<List<C曲リストノード>> walk = null;
			walk = ( list ) =>
			{
				if( list == null ) return;
				foreach( var n in list )
				{
					if( n.eノード種別 == C曲リストノード.Eノード種別.SCORE ) nodes.Add( n );
					if( n.list子リスト != null ) walk( n.list子リスト );
				}
			};
			walk( TJAPlayer3.Songs管理.list曲ルート );
			var titles = new List<string>();
			foreach( var n in nodes ) titles.Add( n.strタイトル ?? "" );
			var hits = CSongSearch.Filter( titles, this.strSearchQuery );
			if( hits.Count > 0 )
			{
				int idx = titles.IndexOf( hits[ 0 ] );
				if( idx >= 0 ) this.act曲リスト.t曲へジャンプ( nodes[ idx ] );
			}
		}
		// CowTaiko: dan-i dojo select overlay (F11) for the current mode.
		private bool b段位選択中;
		private List<CDanData> list段位;
		private int n段位カーソル;
		private string str段位メッセージ = "";
		private void t段位選択開始()
		{
			this.list段位 = CMode.LoadDanList();
			this.n段位カーソル = 0;
			this.b段位選択中 = true;
			this.str段位メッセージ = this.list段位.Count == 0
				? "DAN: no dan.json in this mode folder" : "";
		}
		private bool t段位曲へジャンプ( string chartPath )
		{
			if( string.IsNullOrEmpty( chartPath ) ) return false;
			string file = System.IO.Path.GetFileName( chartPath );
			C曲リストノード found = null;
			Action<List<C曲リストノード>> walk = null;
			walk = ( list ) =>
			{
				if( list == null || found != null ) return;
				foreach( var n in list )
				{
					if( n.eノード種別 == C曲リストノード.Eノード種別.SCORE && n.arスコア != null )
						foreach( var sc in n.arスコア )
							if( sc != null && sc.ファイル情報.ファイルの絶対パス != null
								&& string.Equals( System.IO.Path.GetFileName( sc.ファイル情報.ファイルの絶対パス ), file, StringComparison.OrdinalIgnoreCase ) )
							{ found = n; return; }
					if( n.list子リスト != null ) walk( n.list子リスト );
					if( found != null ) return;
				}
			};
			walk( TJAPlayer3.Songs管理.list曲ルート );
			if( found == null ) return false;
			this.act曲リスト.t曲へジャンプ( found );
			return true;
		}
		private void t段位決定()
		{
			if( this.list段位 == null || this.list段位.Count == 0 ) { this.b段位選択中 = false; return; }
			var dan = this.list段位[ this.n段位カーソル ];
			CDanSession.Start( dan );
			this.b段位選択中 = false;
			if( !this.t段位曲へジャンプ( CDanSession.Current.NextSongPath ) )
			{
				this.str段位メッセージ = "DAN song not in list: " + System.IO.Path.GetFileName( CDanSession.Current.NextSongPath ?? "" );
				CDanSession.Abort();
			}
			else
			{
				this.str段位メッセージ = "DAN START: " + dan.DanMiniPlateText + " 1/" + dan.DanSongs.Count;
				TJAPlayer3.Skin.sound決定音.t再生する();
			}
		}
		private void tDonkatsu表示()
		{
			try
			{
				string path = this.str現在の譜面パス();
				bool fav = path != null && this.SongLists.IsFavorite( path );
				string line = "MODE:" + CMode.AsciiName(CMode.Current) + " [F10] DAN[F11]  CABINET:" + CCabinet.AsciiName + " [F9]  FAV:" + ( fav ? "ON" : "OFF" ) + " [F4]  RECENT:" + this.SongLists.Recent.Count + "  FAVS:" + this.SongLists.Favorites.Count + "  [F8]SEARCH";
				TJAPlayer3.act文字コンソール.tPrint( 8, 8, C文字コンソール.Eフォント種別.白, line );
				if( !string.IsNullOrEmpty( this.str段位メッセージ ) )
					TJAPlayer3.act文字コンソール.tPrint( 8, 48, C文字コンソール.Eフォント種別.赤, this.str段位メッセージ );
				if( CDanSession.Current != null && !CDanSession.Current.IsFinished )
					TJAPlayer3.act文字コンソール.tPrint( 8, 68, C文字コンソール.Eフォント種別.白, "DAN " + CDanSession.Current.ProgressText );
				if( this.b段位選択中 && this.list段位 != null )
				{
					TJAPlayer3.act文字コンソール.tPrint( 8, 88, C文字コンソール.Eフォント種別.白,
						"DAN SELECT (" + CMode.AsciiName(CMode.Current) + ") ka:move don:decide Esc:back" );
					for( int i = 0; i < this.list段位.Count && i < 18; i++ )
					{
						var d = this.list段位[ i ];
						string mark = i == this.n段位カーソル ? ">" : " ";
						TJAPlayer3.act文字コンソール.tPrint( 8, 108 + i * 20,
							i == this.n段位カーソル ? C文字コンソール.Eフォント種別.赤 : C文字コンソール.Eフォント種別.白,
							mark + " " + d.DanMiniPlateText + " (" + d.DanSongs.Count + " songs)" );
					}
				}
				if( this.bSearchMode )
					TJAPlayer3.act文字コンソール.tPrint( 8, 28, C文字コンソール.Eフォント種別.赤, "SEARCH: " + this.strSearchQuery + "_" );
			}
			catch { }
		}


		// DonkatsuBeat: song select -> difficulty select. Color
		// cabinet: horizontal song cards. Nijiiro cabinet:
		// vertical scrolling song list.
		// Reference (layout/flow only, no code or assets copied): genre
		// board on top, song boards in a horizontal row (centre board
		// open), don decides a song and opens the difficulty cards
		// (もどる / かんたん / ふつう / むずかしい / おに / 裏おに with
		// star levels), ka moves, don decides, Esc goes back. Remaining
		// time and a song counter are shown; the timer is display-only
		// (free play, no forced exit). The legacy list stays underneath
		// as the selection engine (BOX entry, presound, F4/F8/F9), so
		// existing behaviour is preserved if this overlay fails to draw.
		private bool b難易度選択中;
		private int n難易度カーソル;
		private DateTime dt選曲タイマー開始 = DateTime.Now;
		private DateTime dtカード移動時刻 = DateTime.MinValue;
		private int nカード移動方向;
		private CTexture tx選曲画面;
		private string str選曲画面キー;
		private static readonly string[] str難易度名 =
			{ "かんたん", "ふつう", "むずかしい", "おに", "裏おに" };
		private static readonly Color[] col難易度 =
		{
			Color.FromArgb(80, 190, 240), Color.FromArgb(120, 210, 90),
			Color.FromArgb(250, 200, 60), Color.FromArgb(240, 70, 60),
			Color.FromArgb(160, 80, 200)
		};

		private List<C曲リストノード> list兄弟ノード( C曲リストノード node )
		{
			if( node == null ) return null;
			if( node.r親ノード != null
				&& node.r親ノード.list子リスト != null
				&& node.r親ノード.list子リスト.Count > 0 )
				return node.r親ノード.list子リスト;
			return TJAPlayer3.Songs管理.list曲ルート;
		}
		private bool b難易度あり( C曲リストノード node, int diff )
		{
			return node != null && diff >= 0 && diff < 5
				&& node.arスコア != null
				&& diff < node.arスコア.Length
				&& node.arスコア[ diff ] != null;
		}
		private int n難易度レベル( C曲リストノード node, int diff )
		{
			try
			{
				if( node != null && node.nLevel != null
					&& diff < node.nLevel.Length )
					return node.nLevel[ diff ];
			}
			catch { }
			return 0;
		}
		private void t難易度選択開始()
		{
			var node = this.r現在選択中の曲;
			if( node == null ) return;
			int cursor = this.n現在選択中の曲の難易度;
			if( cursor < 0 || cursor > 4 || !this.b難易度あり( node, cursor ) )
			{
				cursor = 0;
				for( int i = 0; i < 5; i++ )
					if( this.b難易度あり( node, i ) ) { cursor = i; break; }
			}
			this.n難易度カーソル = cursor;
			this.b難易度選択中 = true;
			this.dt選曲タイマー開始 = DateTime.Now;
			this.dtカード移動時刻 = DateTime.Now;
			this.nカード移動方向 = 0;
			this.str選曲画面キー = null;
		}
		private void t難易度選択取消()
		{
			this.b難易度選択中 = false;
			this.dt選曲タイマー開始 = DateTime.Now;
			this.str選曲画面キー = null;
			TJAPlayer3.Skin.sound取消音.t再生する();
		}
		private void t難易度カーソル移動( int dir )
		{
			var node = this.r現在選択中の曲;
			if( node == null ) return;
			// Cursor positions: -1 = もどる, 0..4 = courses that exist.
			int next = this.n難易度カーソル;
			for( int step = 0; step < 7; step++ )
			{
				next += dir;
				if( next < -1 || next > 4 )
				{
					if( !CCabinet.DiffCursorWraps ) return; // stop at ends
					next = next < -1 ? 4 : -1;
				}
				if( next == -1 || this.b難易度あり( node, next ) )
					break;
			}
			if( next == this.n難易度カーソル ) return;
			this.n難易度カーソル = next;
			this.dt選曲タイマー開始 = DateTime.Now;
			this.dtカード移動時刻 = DateTime.Now;
			this.nカード移動方向 = dir;
			TJAPlayer3.Skin.soundカーソル移動音.t再生する();
		}
		private void t難易度決定()
		{
			if( this.n難易度カーソル < 0 )
			{
				this.t難易度選択取消();
				return;
			}
			// Move the anchor difficulty to the chosen course using the
			// existing cycler, then start through the legacy path.
			for( int i = 0; i < 8
				&& this.n現在選択中の曲の難易度 != this.n難易度カーソル; i++ )
				this.act曲リスト.t難易度レベルをひとつ進める();
			this.b難易度選択中 = false;
			this.str選曲画面キー = null;
			if( TJAPlayer3.Skin.sound曲決定音.b読み込み成功 )
				TJAPlayer3.Skin.sound曲決定音.t再生する();
			else
				TJAPlayer3.Skin.sound決定音.t再生する();
			this.t曲を選択する( this.n難易度カーソル );
		}
		private string str選曲画面キー生成()
		{
			var node = this.r現在選択中の曲;
			if( node == null ) return "none";
			var siblings = this.list兄弟ノード( node );
			int index = siblings != null ? siblings.IndexOf( node ) : -1;
			var sb = new StringBuilder();
			sb.Append( CCabinet.AsciiName ).Append( '|' )
				.Append( this.b難易度選択中 ? "diff" : "song" ).Append( '|' )
				.Append( this.n難易度カーソル ).Append( '|' )
				.Append( index ).Append( '/' )
				.Append( siblings != null ? siblings.Count : 0 ).Append( '|' )
				.Append( node.strタイトル ).Append( '|' )
				.Append( node.strジャンル ).Append( '|' )
				.Append( node.eノード種別 ).Append( '|' )
				.Append( this.n現在選択中の曲の難易度 );
			for( int i = 0; i < 5; i++ )
				sb.Append( '|' ).Append( this.b難易度あり( node, i )
					? this.n難易度レベル( node, i ).ToString() : "-" );
			if( siblings != null && index >= 0 )
				for( int o = -4; o <= 4; o++ )
				{
					int j = ( index + o ) % siblings.Count;
					if( j < 0 ) j += siblings.Count;
					sb.Append( '|' ).Append( siblings[ j ].strタイトル );
				}
			string path = this.str現在の譜面パス();
			sb.Append( '|' ).Append( path != null
				&& this.SongLists.IsFavorite( path ) ? "fav" : "" );
			return sb.ToString();
		}
		private void t選曲画面表示()
		{
			try
			{
				string key = this.str選曲画面キー生成();
				if( key != this.str選曲画面キー || this.tx選曲画面 == null )
				{
					using( var bmp = this.DrawSelectScreen() )
					{
						var tx = new CTexture( TJAPlayer3.app.Device, bmp,
							TJAPlayer3.TextureFormat );
						TJAPlayer3.t安全にDisposeする( ref this.tx選曲画面 );
						this.tx選曲画面 = tx;
					}
					this.str選曲画面キー = key;
				}
				// Slide-in: Nijiiro snaps, Color swings (CCabinet).
				double elapsed = ( DateTime.Now
					- this.dtカード移動時刻 ).TotalMilliseconds;
				int offset = 0;
				if( elapsed < CCabinet.SelectCardAnimMs )
				{
					double t = 1.0 - elapsed / CCabinet.SelectCardAnimMs;
					offset = (int)( this.nカード移動方向
						* CCabinet.SelectCardAnimPx * t * t );
				}
				// Nijiiro song list scrolls vertically, so its
				// slide-in is vertical; Color cards slide sideways.
				if( CCabinet.IsNijiiro && !this.b難易度選択中 )
					this.tx選曲画面.t2D描画( TJAPlayer3.app.Device, 0, offset );
				else
					this.tx選曲画面.t2D描画( TJAPlayer3.app.Device, offset, 0 );
				// Remaining time (display only; free play).
				int remain = 90 - (int)( DateTime.Now
					- this.dt選曲タイマー開始 ).TotalSeconds;
				if( remain < 0 ) remain = 0;
				TJAPlayer3.act文字コンソール.tPrint( 1160, 8,
					remain < 10
						? C文字コンソール.Eフォント種別.赤
						: C文字コンソール.Eフォント種別.白,
					"TIME " + remain );
			}
			catch( Exception e )
			{
				// Overlay failure must not break song select; the
				// legacy list underneath remains usable.
				Trace.TraceError( e.ToString() );
				TJAPlayer3.t安全にDisposeする( ref this.tx選曲画面 );
				this.str選曲画面キー = "error";
			}
		}
		private Bitmap DrawSelectScreen()
		{
			var bmp = new Bitmap( 1280, 720 );
			using( var g = Graphics.FromImage( bmp ) )
			{
				g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
				g.TextRenderingHint =
					System.Drawing.Text.TextRenderingHint.AntiAlias;
				bool nijiiro = CCabinet.IsNijiiro;
				// Nijiiro: temporary TaikoOne skin images
				// (CNijiiroTempImages); code-drawn fallback.
				bool imageBg = nijiiro
					&& CNijiiroTempImages.TryDrawSelectBackground( g );
				if( !imageBg )
				{
				using( var grad = new System.Drawing.Drawing2D.LinearGradientBrush(
					new Rectangle( 0, 0, 1280, 720 ),
					CCabinet.SelectBgTop, CCabinet.SelectBgBottom, 90f ) )
					g.FillRectangle( grad, 0, 0, 1280, 720 );
				if( nijiiro )
				{
					Color[] rainbow =
					{
						Color.FromArgb( 150, 255, 80, 80 ),
						Color.FromArgb( 150, 255, 160, 60 ),
						Color.FromArgb( 150, 255, 230, 80 ),
						Color.FromArgb( 150, 120, 220, 120 ),
						Color.FromArgb( 150, 90, 180, 255 ),
						Color.FromArgb( 150, 170, 120, 255 )
					};
					for( int i = 0; i < rainbow.Length; i++ )
						using( var pen = new Pen( rainbow[ i ], 24 ) )
							g.DrawArc( pen, 140 - i * 26, -430 - i * 26,
								1000 + i * 52, 1000 + i * 52, 15, 150 );
				}
				g.FillRectangle( new SolidBrush( CCabinet.EntryGround ),
					0, 615, 1280, 105 );
				}

				var node = this.r現在選択中の曲;
				if( this.b難易度選択中 && node != null )
					this.DrawDifficultyCards( g, node );
				else if( CCabinet.IsNijiiro )
					this.DrawSongListVertical( g, node );
				else
					this.DrawSongCards( g, node );

				g.FillRectangle( new SolidBrush( CCabinet.GuideBar ),
					0, 618, 1280, 52 );
				this.DrawSelectText( g,
					this.b難易度選択中
						? "フチでえらんで　面で決定　Escでもどる"
						: "フチでえらんで　面で決定",
					430, 626, 30f, Color.White, Color.Black );
				this.DrawSelectText( g, "フリープレイ",
					560, 678, 28f, Color.White, Color.Black );
			}
			return bmp;
		}
		private void DrawSongCards( Graphics g, C曲リストノード node )
		{
			this.DrawSelectText( g, "曲をえらぶ", 28, 14, 54f,
				Color.White, CCabinet.HeaderOutline );
			this.DrawSelectText( g, CCabinet.DisplayName + " [F9]",
				930, 26, 32f, Color.White, CCabinet.HeaderOutline );
			if( node == null )
			{
				this.DrawSelectText( g, "曲が見つかりません",
					440, 300, 44f, Color.White, Color.Black );
				return;
			}
			var siblings = this.list兄弟ノード( node );
			int index = siblings != null ? siblings.IndexOf( node ) : -1;
			string genre = !string.IsNullOrEmpty( node.strジャンル )
				? node.strジャンル
				: ( node.r親ノード != null
					? node.r親ノード.strタイトル : "" );
			// Genre board (top centre) + song counter.
			var genreRect = new Rectangle( 340, 84, 600, 64 );
			this.FillSelectBoard( g, genreRect, true );
			this.DrawSelectFitted( g,
				string.IsNullOrEmpty( genre ) ? "ジャンル" : genre,
				genreRect.X + 24, genreRect.Y + 10, 38f,
				genreRect.Width - 48, Color.Black );
			if( siblings != null && index >= 0 )
				this.DrawSelectText( g,
					( index + 1 ) + " / " + siblings.Count,
					1080, 96, 34f, Color.White, Color.Black );

			int centerW = CCabinet.SelectCenterCardWidth;
			int centerH = CCabinet.SelectCenterCardHeight;
			int sideW = CCabinet.SelectSideCardWidth;
			int gap = CCabinet.SelectCardGap;
			int centerX = ( 1280 - centerW ) / 2;
			int centerY = 190;
			for( int o = -2; o <= 2; o++ )
			{
				C曲リストノード cardNode = node;
				if( siblings != null && siblings.Count > 0 && index >= 0 )
				{
					int j = ( index + o ) % siblings.Count;
					if( j < 0 ) j += siblings.Count;
					cardNode = siblings[ j ];
				}
				else if( o != 0 ) continue;
				bool center = o == 0;
				int w = center ? centerW : sideW;
				int h = center ? centerH : centerH - 70;
				int x = center ? centerX
					: centerX + ( o < 0
						? o * ( sideW + gap ) - ( centerW - sideW )
						: centerW + gap + ( o - 1 ) * ( sideW + gap ) );
				int y = center ? centerY : centerY + 35;
				var rect = new Rectangle( x, y, w, h );
				this.FillSelectBoard( g, rect, center );
				string kind = cardNode.eノード種別
						== C曲リストノード.Eノード種別.BOX ? "フォルダ"
					: cardNode.eノード種別
						== C曲リストノード.Eノード種別.BACKBOX ? "もどる"
					: cardNode.eノード種別
						== C曲リストノード.Eノード種別.RANDOM ? "ランダム"
					: cardNode.strジャンル;
				if( !string.IsNullOrEmpty( kind ) )
					this.DrawSelectFitted( g, kind, x + 20, y + 14,
						center ? 28f : 22f, w - 40, Color.Gray );
				this.DrawSelectFitted( g, cardNode.strタイトル ?? "",
					x + 20, y + ( center ? 58 : 48 ),
					center ? 52f : 34f, w - 40, Color.Black );
				if( center && !string.IsNullOrEmpty( cardNode.strサブタイトル ) )
					this.DrawSelectFitted( g, cardNode.strサブタイトル,
						x + 20, y + 128, 26f, w - 40, Color.Gray );
				if( center
					&& cardNode.eノード種別
						== C曲リストノード.Eノード種別.SCORE )
				{
					// Course chips with star levels on the open board.
					int chipX = x + 20;
					for( int i = 0; i < 5; i++ )
					{
						if( !this.b難易度あり( cardNode, i ) ) continue;
						var chip = new Rectangle( chipX, y + h - 64, 92, 44 );
						using( var chipPath = this.SelectRounded( chip, 10 ) )
						{
							g.FillPath( new SolidBrush( col難易度[ i ] ), chipPath );
							g.DrawPath( new Pen( Color.White, 3 ), chipPath );
						}
						this.DrawSelectFitted( g,
							"★" + this.n難易度レベル( cardNode, i ),
							chip.X + 10, chip.Y + 6, 28f, 76, Color.White );
						chipX += 100;
					}
					string path = this.str現在の譜面パス();
					if( path != null && this.SongLists.IsFavorite( path ) )
						this.DrawSelectText( g, "★お気に入り",
							x + w - 190, y + 14, 28f,
							Color.FromArgb( 230, 160, 0 ), Color.White );
				}
				if( center
					&& cardNode.eノード種別
						== C曲リストノード.Eノード種別.BOX
					&& cardNode.list子リスト != null )
					this.DrawSelectText( g,
						cardNode.list子リスト.Count + "曲",
						x + 20, y + h - 58, 32f, Color.Black, Color.White );
			}
		}
		// Nijiiro cabinet: vertical scrolling song list (centre row
		// is the selected song, neighbours above/below). Row bars
		// are genre-coloured and the selected row is yellow, with
		// proportions scaled from measured skin bars (934x133 and
		// the selected panel at 1920x1080). Layout/colour only;
		// no image files copied. Color cabinet keeps the
		// horizontal cards (DrawSongCards).
		private void DrawSongListVertical( Graphics g, C曲リストノード node )
		{
			this.DrawSelectText( g, "曲をえらぶ", 28, 14, 54f,
				Color.White, CCabinet.HeaderOutline );
			this.DrawSelectText( g, CCabinet.DisplayName + " [F9]",
				930, 26, 32f, Color.White, CCabinet.HeaderOutline );
			if( node == null )
			{
				this.DrawSelectText( g, "曲が見つかりません",
					440, 300, 44f, Color.White, Color.Black );
				return;
			}
			var siblings = this.list兄弟ノード( node );
			int index = siblings != null ? siblings.IndexOf( node ) : -1;
			string genre = !string.IsNullOrEmpty( node.strジャンル )
				? node.strジャンル
				: ( node.r親ノード != null
					? node.r親ノード.strタイトル : "" );
			var genreRect = new Rectangle( 340, 84, 600, 64 );
			this.FillSelectBoard( g, genreRect, true );
			this.DrawSelectFitted( g,
				string.IsNullOrEmpty( genre ) ? "ジャンル" : genre,
				genreRect.X + 24, genreRect.Y + 10, 38f,
				genreRect.Width - 48, Color.Black );
			if( siblings != null && index >= 0 )
				this.DrawSelectText( g,
					( index + 1 ) + " / " + siblings.Count,
					1080, 96, 34f, Color.White, Color.Black );

			int centerH = CCabinet.SelectListCenterRowHeight;
			int rowH = CCabinet.SelectListRowHeight;
			int gap = CCabinet.SelectListRowGap;
			int centerW = CCabinet.SelectListCenterRowWidth;
			int rowW = CCabinet.SelectListRowWidth;
			int totalH = centerH + ( rowH + gap ) * 4;
			int y = 164 + ( 444 - totalH ) / 2;
			for( int o = -2; o <= 2; o++ )
			{
				C曲リストノード rowNode = node;
				if( siblings != null && siblings.Count > 0 && index >= 0 )
				{
					int j = ( index + o ) % siblings.Count;
					if( j < 0 ) j += siblings.Count;
					rowNode = siblings[ j ];
				}
				else if( o != 0 )
				{
					y += rowH + gap;
					continue;
				}
				bool center = o == 0;
				int w = center ? centerW : rowW;
				int h = center ? centerH : rowH;
				int x = ( 1280 - w ) / 2;
				var rect = new Rectangle( x, y, w, h );
				string kind = rowNode.eノード種別
						== C曲リストノード.Eノード種別.BOX ? "フォルダ"
					: rowNode.eノード種別
						== C曲リストノード.Eノード種別.BACKBOX ? "もどる"
					: rowNode.eノード種別
						== C曲リストノード.Eノード種別.RANDOM ? "ランダム"
					: rowNode.strジャンル;
				// Genre-coloured bar; selected row is yellow.
				Color barColor = center ? CCabinet.NijiiroSelected
					: CCabinet.GenreColor( rowNode.strジャンル );
				using( var barPath = this.SelectRounded( rect, 18 ) )
				{
					g.FillPath( new SolidBrush( barColor ), barPath );
					g.DrawPath( new Pen( Color.Black, center ? 6 : 4 ), barPath );
				}
				if( center )
				{
					if( !string.IsNullOrEmpty( kind ) )
						this.DrawSelectFitted( g, kind, x + 24, y + 8,
							24f, w - 48, Color.Gray );
					this.DrawSelectFitted( g, rowNode.strタイトル ?? "",
						x + 24, y + 34, 44f, w - 48, Color.Black );
					if( !string.IsNullOrEmpty( rowNode.strサブタイトル ) )
						this.DrawSelectFitted( g, rowNode.strサブタイトル,
							x + 24, y + h - 30, 22f, w - 360, Color.Gray );
					if( rowNode.eノード種別
						== C曲リストノード.Eノード種別.SCORE )
					{
						int chipX = x + w - 24;
						for( int i = 4; i >= 0; i-- )
						{
							if( !this.b難易度あり( rowNode, i ) ) continue;
							chipX -= 84;
							var chip = new Rectangle( chipX, y + h - 52, 76, 40 );
							using( var chipPath = this.SelectRounded( chip, 10 ) )
							{
								g.FillPath( new SolidBrush( CCabinet.DiffColor( i ) ), chipPath );
								g.DrawPath( new Pen( Color.White, 3 ), chipPath );
							}
							this.DrawSelectFitted( g,
								"★" + this.n難易度レベル( rowNode, i ),
								chip.X + 8, chip.Y + 5, 26f, 62, Color.White );
						}
						string path = this.str現在の譜面パス();
						if( path != null && this.SongLists.IsFavorite( path ) )
							this.DrawSelectText( g, "★お気に入り",
								x + w - 190, y + 8, 26f,
								Color.FromArgb( 230, 160, 0 ), Color.White );
					}
					if( rowNode.eノード種別
						== C曲リストノード.Eノード種別.BOX
						&& rowNode.list子リスト != null )
						this.DrawSelectText( g,
							rowNode.list子リスト.Count + "曲",
							x + w - 130, y + h - 48, 30f,
							Color.Black, Color.White );
				}
				else
				{
					this.DrawSelectFitted( g, rowNode.strタイトル ?? "",
						x + 24, y + 16, 34f, w - 260, Color.White );
					if( !string.IsNullOrEmpty( kind ) )
						this.DrawSelectFitted( g, kind,
							x + w - 220, y + 20, 24f, 196, Color.White );
				}
				y += h + gap;
			}
		}
		private void DrawDifficultyCards( Graphics g, C曲リストノード node )
		{
			this.DrawSelectText( g, "むずかしさをえらぶ", 28, 14, 54f,
				Color.White, CCabinet.HeaderOutline );
			this.DrawSelectText( g, CCabinet.DisplayName + " [F9]",
				930, 26, 32f, Color.White, CCabinet.HeaderOutline );
			// Song title board above the course cards.
			var titleRect = new Rectangle( 240, 92, 800, 92 );
			this.FillSelectBoard( g, titleRect, true );
			this.DrawSelectFitted( g, node.strタイトル ?? "",
				titleRect.X + 28, titleRect.Y + 12, 44f,
				titleRect.Width - 56, Color.Black );
			if( !string.IsNullOrEmpty( node.strサブタイトル ) )
				this.DrawSelectFitted( g, node.strサブタイトル,
					titleRect.X + 28, titleRect.Y + 58, 24f,
					titleRect.Width - 56, Color.Gray );

			// もどる + 5 courses, horizontal cards.
			// Nijiiro cards are taller/narrower (measured
			// 200x360 at 1920x1080, scaled to 1280x720).
			int cardW = CCabinet.IsNijiiro ? 150 : 184;
			int cardH = CCabinet.IsNijiiro ? 320 : 300;
			int gap = CCabinet.IsNijiiro ? 14 : 18;
			int totalW = cardW * 6 + gap * 5;
			int startX = ( 1280 - totalW ) / 2;
			int baseY = 240;
			for( int i = -1; i < 5; i++ )
			{
				bool selected = i == this.n難易度カーソル;
				bool available = i < 0 || this.b難易度あり( node, i );
				int x = startX + ( i + 1 ) * ( cardW + gap );
				int y = baseY - ( selected ? CCabinet.DiffCardPopPx : 0 );
				var rect = new Rectangle( x, y, cardW, cardH );
				this.FillSelectBoard( g, rect, selected );
				Color band = i < 0 ? Color.FromArgb( 120, 120, 120 )
					: CCabinet.IsNijiiro ? CCabinet.DiffColor( i )
					: col難易度[ i ];
				if( !available ) band = Color.FromArgb( 170, 170, 170 );
				g.FillRectangle( new SolidBrush( band ),
					x + 6, y + 6, cardW - 12, 54 );
				string name = i < 0 ? "もどる" : str難易度名[ i ];
				this.DrawSelectFitted( g, name, x + 12, y + 78,
					i == 2 ? 34f : 40f, cardW - 24,
					available ? Color.Black : Color.Gray );
				if( i >= 0 )
				{
					if( available )
					{
						int level = this.n難易度レベル( node, i );
						this.DrawSelectText( g, "★×" + level,
							x + 28, y + 150, 44f,
							Color.FromArgb( 230, 160, 0 ), Color.White );
						string stars = new string( '★',
							Math.Max( 0, Math.Min( 10, level ) ) );
						this.DrawSelectFitted( g, stars, x + 12, y + 214,
							24f, cardW - 24,
							Color.FromArgb( 230, 160, 0 ) );
					}
					else
					{
						this.DrawSelectText( g, "なし", x + 52, y + 160,
							36f, Color.Gray, Color.White );
					}
				}
				if( selected )
					this.DrawSelectText( g, "▼", x + cardW / 2 - 20,
						y - 44, 40f, Color.FromArgb( 240, 60, 60 ),
						Color.White );
			}
		}
		private void FillSelectBoard( Graphics g, Rectangle rect,
			bool selected )
		{
			using( var path = this.SelectRounded( rect, 18 ) )
			using( var grad = new System.Drawing.Drawing2D.LinearGradientBrush(
				rect,
				selected ? CCabinet.SelectBoardSelectedTop
					: CCabinet.SelectBoardTop,
				selected ? CCabinet.SelectBoardSelectedBottom
					: CCabinet.SelectBoardBottom, 90f ) )
			{
				g.FillPath( grad, path );
				if( CCabinet.IsNijiiro )
				{
					Color[] stripe =
					{
						Color.FromArgb( 255, 80, 80 ),
						Color.FromArgb( 255, 160, 60 ),
						Color.FromArgb( 255, 230, 80 ),
						Color.FromArgb( 120, 220, 120 ),
						Color.FromArgb( 90, 180, 255 ),
						Color.FromArgb( 170, 120, 255 )
					};
					int sw = rect.Width / stripe.Length;
					for( int i = 0; i < stripe.Length; i++ )
						g.FillRectangle( new SolidBrush( stripe[ i ] ),
							rect.X + i * sw, rect.Y,
							i == stripe.Length - 1
								? rect.Width - i * sw : sw, 16 );
				}
				g.DrawPath( new Pen( CCabinet.SelectBoardBorder,
					selected ? 6 : 4 ), path );
			}
		}
		private System.Drawing.Drawing2D.GraphicsPath SelectRounded(
			Rectangle r, int radius )
		{
			var p = new System.Drawing.Drawing2D.GraphicsPath();
			int d = radius * 2;
			p.AddArc( r.X, r.Y, d, d, 180, 90 );
			p.AddArc( r.Right - d, r.Y, d, d, 270, 90 );
			p.AddArc( r.Right - d, r.Bottom - d, d, d, 0, 90 );
			p.AddArc( r.X, r.Bottom - d, d, d, 90, 90 );
			p.CloseFigure();
			return p;
		}
		private void DrawSelectFitted( Graphics g, string text,
			int x, int y, float size, int maxWidth, Color fore )
		{
			if( string.IsNullOrEmpty( text ) ) return;
			float s = size;
			while( s > 16f )
			{
				using( var f = new Font( FontUtilities.FallbackFontName,
					s, FontStyle.Bold, GraphicsUnit.Pixel ) )
					if( g.MeasureString( text, f ).Width <= maxWidth )
						break;
				s -= 2f;
			}
			using( var f = new Font( FontUtilities.FallbackFontName,
				s, FontStyle.Bold, GraphicsUnit.Pixel ) )
			using( var brush = new SolidBrush( fore ) )
				g.DrawString( text, f, brush, x, y );
		}
		private void DrawSelectText( Graphics g, string text,
			int x, int y, float size, Color fore, Color outline )
		{
			using( var f = new Font( FontUtilities.FallbackFontName,
				size, FontStyle.Bold, GraphicsUnit.Pixel ) )
			{
				using( var ob = new SolidBrush( outline ) )
					for( int dx = -2; dx <= 2; dx += 2 )
						for( int dy = -2; dy <= 2; dy += 2 )
							if( dx != 0 || dy != 0 )
								g.DrawString( text, f, ob, x + dx, y + dy );
				using( var fb = new SolidBrush( fore ) )
					g.DrawString( text, f, fb, x, y );
			}
		}

		// コンストラクタ
		public CStage選曲()
		{
			base.eステージID = CStage.Eステージ.選曲;
			base.eフェーズID = CStage.Eフェーズ.共通_通常状態;
			base.b活性化してない = true;
			base.list子Activities.Add( this.actオプションパネル = new CActオプションパネル() );
            base.list子Activities.Add( this.actFIFO = new CActFIFOBlack() );
			base.list子Activities.Add( this.actFIfrom結果画面 = new CActFIFOBlack() );
			//base.list子Activities.Add( this.actFOtoNowLoading = new CActFIFOBlack() );
            base.list子Activities.Add( this.actFOtoNowLoading = new CActFIFOStart() );
			base.list子Activities.Add( this.act曲リスト = new CActSelect曲リスト() );
			base.list子Activities.Add( this.actステータスパネル = new CActSelectステータスパネル() );
			base.list子Activities.Add( this.act演奏履歴パネル = new CActSelect演奏履歴パネル() );
			base.list子Activities.Add( this.actPreimageパネル = new CActSelectPreimageパネル() );
			base.list子Activities.Add( this.actPresound = new CActSelectPresound() );
			base.list子Activities.Add( this.actInformation = new CActSelectInformation() );
			base.list子Activities.Add( this.actSortSongs = new CActSortSongs() );
			base.list子Activities.Add( this.actShowCurrentPosition = new CActSelectShowCurrentPosition() );
			base.list子Activities.Add( this.actQuickConfig = new CActSelectQuickConfig() );
			//base.list子Activities.Add( this.act難易度選択画面 = new CActSelect難易度選択画面() );

			this.CommandHistory = new CCommandHistory();		// #24063 2011.1.16 yyagi
		}
		
		
		// メソッド

		public void t選択曲変更通知()
		{
			this.actPreimageパネル.t選択曲が変更された();
			this.actPresound.t選択曲が変更された();
			this.act演奏履歴パネル.t選択曲が変更された();
			this.actステータスパネル.t選択曲が変更された();
		}

		// CStage 実装

		/// <summary>
		/// 曲リストをリセットする
		/// </summary>
		/// <param name="cs"></param>
		public void Refresh( CSongs管理 cs, bool bRemakeSongTitleBar)
		{
			this.act曲リスト.Refresh( cs, bRemakeSongTitleBar );
		}

		public override void On活性化()
		{
			Trace.TraceInformation( "選曲ステージを活性化します。" );
			Trace.Indent();
			try
			{
                this.eフェードアウト完了時の戻り値 = E戻り値.継続;
				this.bBGM再生済み = false;
				this.b難易度選択中 = false;
				this.b段位選択中 = false;
				try
				{
					if( CDanSession.Current != null )
					{
						if( CDanSession.Current.IsFinished )
						{
							int j = CDanSession.Current.FinalJudge;
							this.str段位メッセージ = "DAN RESULT: " + CDanSession.Current.Data.DanMiniPlateText
								+ ( j >= 2 ? " GOLD" : j == 1 ? " RED" : " FAIL" );
							CDanSession.Abort();
						}
						else if( CDanSession.Current.Index > 0 )
						{
							this.str段位メッセージ = "DAN NEXT: " + CDanSession.Current.ProgressText;
							this.t段位曲へジャンプ( CDanSession.Current.NextSongPath );
						}
					}
				}
				catch { }
				this.dt選曲タイマー開始 = DateTime.Now;
				this.str選曲画面キー = null;
				for( int i = 0; i < 4; i++ )
					this.ctキー反復用[ i ] = new CCounter( 0, 0, 0, TJAPlayer3.Timer );

                //this.act難易度選択画面.bIsDifficltSelect = true;
				base.On活性化();

				this.actステータスパネル.t選択曲が変更された();	// 最大ランクを更新
                // Discord Presenceの更新
                Discord.UpdatePresence("", Properties.Discord.Stage_SongSelect, TJAPlayer3.StartupTime);
            }
			finally
			{
                TJAPlayer3.ConfigIni.eScrollMode = EScrollMode.Normal;
                TJAPlayer3.ConfigIni.bスクロールモードを上書き = false;
                Trace.TraceInformation( "選曲ステージの活性化を完了しました。" );
				Trace.Unindent();
			}
		}
		public override void On非活性化()
		{
			Trace.TraceInformation( "選曲ステージを非活性化します。" );
			Trace.Indent();
			try
			{
				for( int i = 0; i < 4; i++ )
				{
					this.ctキー反復用[ i ] = null;
				}
				base.On非活性化();
			}
			finally
			{
				Trace.TraceInformation( "選曲ステージの非活性化を完了しました。" );
				Trace.Unindent();
			}
		}
		public override void OnManagedリソースの作成()
		{
			if( !base.b活性化してない )
			{
				//this.tx背景 = CDTXMania.tテクスチャの生成( CSkin.Path( @"Graphics\5_background.jpg" ), false );
				//this.tx上部パネル = CDTXMania.tテクスチャの生成( CSkin.Path( @"Graphics\5_header_panel.png" ), false );
				//this.tx下部パネル = CDTXMania.tテクスチャの生成( CSkin.Path( @"Graphics\5_footer panel.png" ) );

				//this.txFLIP = CDTXMania.tテクスチャの生成( CSkin.Path( @"Graphics\5_skill number on gauge etc.png" ), false );
                //this.tx難易度名 = CDTXMania.tテクスチャの生成( CSkin.Path( @"Graphics\5_difficulty name.png" ) );
                //this.txジャンル別背景[0] = CDTXMania.tテクスチャの生成( CSkin.Path( @"Graphics\5_background_Anime.png" ) );
                //this.txジャンル別背景[1] = CDTXMania.tテクスチャの生成( CSkin.Path( @"Graphics\5_background_JPOP.png" ) );
                //this.txジャンル別背景[2] = CDTXMania.tテクスチャの生成( CSkin.Path( @"Graphics\5_background_Game.png" ) );
                //this.txジャンル別背景[3] = CDTXMania.tテクスチャの生成( CSkin.Path( @"Graphics\5_background_Namco.png" ) );
                //this.txジャンル別背景[4] = CDTXMania.tテクスチャの生成( CSkin.Path( @"Graphics\5_background_Classic.png" ) );
                //this.txジャンル別背景[5] = CDTXMania.tテクスチャの生成( CSkin.Path( @"Graphics\5_background_Child.png" ) );
                //this.txジャンル別背景[6] = CDTXMania.tテクスチャの生成( CSkin.Path( @"Graphics\5_background_Variety.png" ) );
                //this.txジャンル別背景[7] = CDTXMania.tテクスチャの生成( CSkin.Path( @"Graphics\5_background_VOCALID.png" ) );
                //this.txジャンル別背景[8] = CDTXMania.tテクスチャの生成( CSkin.Path( @"Graphics\5_background_Other.png" ) );

                //this.tx難易度別背景[0] = CDTXMania.tテクスチャの生成( CSkin.Path( @"Graphics\5_background_Easy.png" ) );
                //this.tx難易度別背景[1] = CDTXMania.tテクスチャの生成( CSkin.Path( @"Graphics\5_background_Normal.png" ) );
                //this.tx難易度別背景[2] = CDTXMania.tテクスチャの生成( CSkin.Path( @"Graphics\5_background_Hard.png" ) );
                //this.tx難易度別背景[3] = CDTXMania.tテクスチャの生成( CSkin.Path( @"Graphics\5_background_Master.png" ) );
                //this.tx難易度別背景[4] = CDTXMania.tテクスチャの生成( CSkin.Path( @"Graphics\5_background_Edit.png" ) );
                //this.tx下部テキスト = CDTXMania.tテクスチャの生成( CSkin.Path( @"Graphics\5_footer text.png" ) );
                this.ct背景スクロール用タイマー = new CCounter(0, TJAPlayer3.Tx.SongSelect_Background?.szテクスチャサイズ.Width ?? 1280, CCabinet.SelectBackgroundScrollIntervalMs, TJAPlayer3.Timer);
				base.OnManagedリソースの作成();
			}
		}
		public override void OnManagedリソースの解放()
		{
			TJAPlayer3.t安全にDisposeする( ref this.tx選曲画面 );
			this.str選曲画面キー = null;
			if( !base.b活性化してない )
			{
				//CDTXMania.tテクスチャの解放( ref this.tx背景 );
				//CDTXMania.tテクスチャの解放( ref this.tx上部パネル );
				//CDTXMania.tテクスチャの解放( ref this.tx下部パネル );
				//CDTXMania.tテクスチャの解放( ref this.txFLIP );
                //CDTXMania.tテクスチャの解放( ref this.tx難易度名 );
                //CDTXMania.tテクスチャの解放( ref this.tx下部テキスト );
                //for( int j = 0; j < 9; j++ )
                //{
                //    CDTXMania.tテクスチャの解放( ref this.txジャンル別背景[ j ] );
                //}
                //for( int j = 0; j < 5; j++ )
                //{
                //    CDTXMania.tテクスチャの解放( ref this.tx難易度別背景[ j ] );
                //}
				base.OnManagedリソースの解放();
			}
		}
		public override int On進行描画()
		{
			if( !base.b活性化してない )
			{
			this.ct背景スクロール用タイマー.t進行Loop();
				#region [ 初めての進行描画 ]
				//---------------------
				if( base.b初めての進行描画 )
				{
					this.ct登場時アニメ用共通 = new CCounter( 0, 100, CCabinet.SelectEntryAnimIntervalMs, TJAPlayer3.Timer );
					if( TJAPlayer3.r直前のステージ == TJAPlayer3.stage結果 )
					{
						this.actFIfrom結果画面.tフェードイン開始();
						base.eフェーズID = CStage.Eフェーズ.選曲_結果画面からのフェードイン;
					}
					else
					{
						this.actFIFO.tフェードイン開始();
						base.eフェーズID = CStage.Eフェーズ.共通_フェードイン;
					}
					this.t選択曲変更通知();
					base.b初めての進行描画 = false;
				}
				//---------------------
				#endregion

				this.ct登場時アニメ用共通.t進行();

			    if (TJAPlayer3.Tx.SongSelect_Background != null)
			    {
			        TJAPlayer3.Tx.SongSelect_Background.t2D描画(TJAPlayer3.app.Device, 0, 0);

			        if (this.r現在選択中の曲 != null)
			        {
			            var genreBack = TJAPlayer3.Tx.SongSelect_GenreBack[CStrジャンルtoNum.ForGenreBackIndex(this.r現在選択中の曲.strジャンル)];
			            if (genreBack != null)
			            {
			                var width = TJAPlayer3.Tx.SongSelect_Background.szテクスチャサイズ.Width;
			                for (int i = 0; i < (1280 / width) + 2; i++)
			                {
			                    genreBack.t2D描画(TJAPlayer3.app.Device, -ct背景スクロール用タイマー.n現在の値 + width * i, 0);
			                }
			            }
			        }
			    }

			    //this.actPreimageパネル.On進行描画();
			//	this.bIsEnumeratingSongs = !this.actPreimageパネル.bIsPlayingPremovie;				// #27060 2011.3.2 yyagi: #PREMOVIE再生中は曲検索を中断する

				this.act曲リスト.On進行描画();

                TJAPlayer3.Tx.SongSelect_Header?.t2D描画( TJAPlayer3.app.Device, 0, 0 );

				this.actInformation.On進行描画();

                TJAPlayer3.Tx.SongSelect_Footer?.t2D描画( TJAPlayer3.app.Device, 0, 720 - TJAPlayer3.Tx.SongSelect_Footer.sz画像サイズ.Height );

                #region ネームプレート
                for (int i = 0; i < Math.Min(TJAPlayer3.ConfigIni.nPlayerCount, TJAPlayer3.Tx.NamePlate.Length); i++)
                {
                    TJAPlayer3.Tx.NamePlate[i]?.t2D描画(TJAPlayer3.app.Device, TJAPlayer3.Skin.SongSelect_NamePlate_X[i], TJAPlayer3.Skin.SongSelect_NamePlate_Y[i]);
                }
                #endregion

                #region[ 下部テキスト ]
                if (TJAPlayer3.Tx.SongSelect_Auto != null)
                {
                    if (TJAPlayer3.ConfigIni.b太鼓パートAutoPlay)
                    {
                        TJAPlayer3.Tx.SongSelect_Auto.t2D描画(TJAPlayer3.app.Device, TJAPlayer3.Skin.SongSelect_Auto_X[0], TJAPlayer3.Skin.SongSelect_Auto_Y[0]);
                    }
                    if (TJAPlayer3.ConfigIni.nPlayerCount > 1 && TJAPlayer3.ConfigIni.b太鼓パートAutoPlay2P)
                    {
                        TJAPlayer3.Tx.SongSelect_Auto.t2D描画(TJAPlayer3.app.Device, TJAPlayer3.Skin.SongSelect_Auto_X[1], TJAPlayer3.Skin.SongSelect_Auto_Y[1]);
                    }
                }
                if (TJAPlayer3.ConfigIni.eGameMode == EGame.完走叩ききりまショー)
                    TJAPlayer3.act文字コンソール.tPrint(0, 0, C文字コンソール.Eフォント種別.白, "GAME: SURVIVAL");
                if (TJAPlayer3.ConfigIni.eGameMode == EGame.完走叩ききりまショー激辛)
                    TJAPlayer3.act文字コンソール.tPrint(0, 0, C文字コンソール.Eフォント種別.白, "GAME: SURVIVAL HARD");
                if (TJAPlayer3.ConfigIni.bSuperHard)
                    TJAPlayer3.act文字コンソール.tPrint(0, 16, C文字コンソール.Eフォント種別.赤, "SUPER HARD MODE : ON");
                if (TJAPlayer3.ConfigIni.eScrollMode == EScrollMode.BMSCROLL)
                    TJAPlayer3.act文字コンソール.tPrint(0, 32, C文字コンソール.Eフォント種別.赤, "BMSCROLL : ON");
                else if (TJAPlayer3.ConfigIni.eScrollMode == EScrollMode.HBSCROLL)
                    TJAPlayer3.act文字コンソール.tPrint(0, 32, C文字コンソール.Eフォント種別.赤, "HBSCROLL : ON");
                if (TJAPlayer3.ConfigIni.eGaugeMode == EGaugeMode.Groove)
                    TJAPlayer3.act文字コンソール.tPrint(0, 48, C文字コンソール.Eフォント種別.赤, "GAUGE : GROOVE");
                else if (TJAPlayer3.ConfigIni.eGaugeMode == EGaugeMode.Hard)
                    TJAPlayer3.act文字コンソール.tPrint(0, 48, C文字コンソール.Eフォント種別.赤, "GAUGE : HARD");
                else if (TJAPlayer3.ConfigIni.eGaugeMode == EGaugeMode.ExHard)
                    TJAPlayer3.act文字コンソール.tPrint(0, 48, C文字コンソール.Eフォント種別.赤, "GAUGE : EXHARD");

                #endregion

                //this.actステータスパネル.On進行描画();

                this.actPresound.On進行描画();
				//if( this.txコメントバー != null )
				{
					//this.txコメントバー.t2D描画( CDTXMania.app.Device, 484, 314 );
				}
				//this.actArtistComment.On進行描画();
                this.act演奏履歴パネル.On進行描画();
				//this.actオプションパネル.On進行描画();
				this.actShowCurrentPosition.On進行描画();								// #27648 2011.3.28 yyagi

                //CDTXMania.act文字コンソール.tPrint( 0, 0, C文字コンソール.Eフォント種別.白, this.n現在選択中の曲の難易度.ToString() );
                TJAPlayer3.Tx.SongSelect_Difficulty?.t2D描画( TJAPlayer3.app.Device, 980, 30, new Rectangle( 0, 70 * this.n現在選択中の曲の難易度, 260, 70 ) );
                this.t選曲画面表示();
                this.tDonkatsu表示();

				if( !this.bBGM再生済み && ( base.eフェーズID == CStage.Eフェーズ.共通_通常状態 ) )
				{
					TJAPlayer3.Skin.bgm選曲画面.t再生する();
					this.bBGM再生済み = true;
				}


//Debug.WriteLine( "パンくず=" + this.r現在選択中の曲.strBreadcrumbs );
                if( this.ctDiffSelect移動待ち != null )
                    this.ctDiffSelect移動待ち.t進行();

				// キー入力
				if( base.eフェーズID == CStage.Eフェーズ.共通_通常状態 )
				{
					#region [ 簡易CONFIGでMore、またはShift+F1: 詳細CONFIG呼び出し ]
					if (  actQuickConfig.bGotoDetailConfig )
					{	// 詳細CONFIG呼び出し
						actQuickConfig.tDeativatePopupMenu();
						this.actPresound.tサウンド停止();
						this.eフェードアウト完了時の戻り値 = E戻り値.コンフィグ呼び出し;	// #24525 2011.3.16 yyagi: [SHIFT]-[F1]でCONFIG呼び出し
						this.actFIFO.tフェードアウト開始();
						base.eフェーズID = CStage.Eフェーズ.共通_フェードアウト;
						TJAPlayer3.Skin.sound取消音.t再生する();
						return 0;
					}
					#endregion
					if ( !this.actSortSongs.bIsActivePopupMenu && !this.actQuickConfig.bIsActivePopupMenu /*&&  !this.act難易度選択画面.bIsDifficltSelect */ )
					{
                        #region [ ESC ]
                        if (!this.b難易度選択中 && TJAPlayer3.Input管理.Keyboard.bキーが押された((int)SlimDX.DirectInput.Key.Escape) && (this.act曲リスト.r現在選択中の曲 != null))// && (  ) ) )
                            if (this.act曲リスト.r現在選択中の曲.r親ノード == null)
                            {   // [ESC]
                                TJAPlayer3.Skin.sound取消音.t再生する();
                                this.eフェードアウト完了時の戻り値 = E戻り値.タイトルに戻る;
                                this.actFIFO.tフェードアウト開始();
                                base.eフェーズID = CStage.Eフェーズ.共通_フェードアウト;
                                return 0;
                            }
                            else
                            {
                                TJAPlayer3.Skin.sound取消音.t再生する();
                                bool bNeedChangeSkin = this.act曲リスト.tBOXを出る();
                                this.actPresound.tサウンド停止();
                            }
                        #endregion
                        #region [ Shift-F1: CONFIG画面 ]
                        if ( ( TJAPlayer3.Input管理.Keyboard.bキーが押されている( (int) SlimDX.DirectInput.Key.RightShift ) || TJAPlayer3.Input管理.Keyboard.bキーが押されている( (int) SlimDX.DirectInput.Key.LeftShift ) ) &&
							TJAPlayer3.Input管理.Keyboard.bキーが押された( (int) SlimDX.DirectInput.Key.F1 ) )
						{	// [SHIFT] + [F1] CONFIG
							this.actPresound.tサウンド停止();
							this.eフェードアウト完了時の戻り値 = E戻り値.コンフィグ呼び出し;	// #24525 2011.3.16 yyagi: [SHIFT]-[F1]でCONFIG呼び出し
							this.actFIFO.tフェードアウト開始();
							base.eフェーズID = CStage.Eフェーズ.共通_フェードアウト;
							TJAPlayer3.Skin.sound取消音.t再生する();
							return 0;
						}
						#endregion
						#region [ F2 簡易オプション ]
						if ( TJAPlayer3.Input管理.Keyboard.bキーが押された( (int) SlimDX.DirectInput.Key.F2 ) )
						{
                            TJAPlayer3.Skin.sound変更音.t再生する();
                            this.actQuickConfig.tActivatePopupMenu( E楽器パート.DRUMS );
						}
						#endregion
						#region [ F3 1PオートON/OFF ]
						if ( TJAPlayer3.Input管理.Keyboard.bキーが押された( (int) SlimDX.DirectInput.Key.F3 ) )
						{
							TJAPlayer3.Skin.sound変更音.t再生する();
                            C共通.bToggleBoolian( ref TJAPlayer3.ConfigIni.b太鼓パートAutoPlay );
						}
                        #endregion
                        #region [ F9 筐体モード切替 (DonkatsuBeat) ]
                        if (TJAPlayer3.Input管理.Keyboard.bキーが押された((int)SlimDX.DirectInput.Key.F9))
                        {
                            TJAPlayer3.Skin.sound変更音.t再生する();
                            CCabinet.Toggle();
                            this.str選曲画面キー = null;
                            this.dtカード移動時刻 = DateTime.Now;
                            // Apply the new background-scroll speed immediately.
                            int bgPos = this.ct背景スクロール用タイマー != null ? this.ct背景スクロール用タイマー.n現在の値 : 0;
                            this.ct背景スクロール用タイマー = new CCounter(0, TJAPlayer3.Tx.SongSelect_Background?.szテクスチャサイズ.Width ?? 1280, CCabinet.SelectBackgroundScrollIntervalMs, TJAPlayer3.Timer);
                            this.ct背景スクロール用タイマー.n現在の値 = bgPos;
                        }
                        #endregion
                        #region [ F10 モード切替 / F11 段位選択 (CowTaiko) ]
                        if (TJAPlayer3.Input管理.Keyboard.bキーが押された((int)SlimDX.DirectInput.Key.F10))
                        {
                            TJAPlayer3.Skin.sound変更音.t再生する();
                            CMode.Next();
                            this.str選曲画面キー = null;
                        }
                        if (!this.b難易度選択中 && TJAPlayer3.Input管理.Keyboard.bキーが押された((int)SlimDX.DirectInput.Key.F11))
                        {
                            TJAPlayer3.Skin.sound変更音.t再生する();
                            if (this.b段位選択中) this.b段位選択中 = false;
                            else this.t段位選択開始();
                        }
                        #endregion
                        #region [ F4 お気に入り / Shift+F4 2Pオート ]
                        if (TJAPlayer3.Input管理.Keyboard.bキーが押された((int)SlimDX.DirectInput.Key.F4))
                        {
                            bool shift = TJAPlayer3.Input管理.Keyboard.bキーが押されている((int)SlimDX.DirectInput.Key.RightShift) || TJAPlayer3.Input管理.Keyboard.bキーが押されている((int)SlimDX.DirectInput.Key.LeftShift);
                            if (shift)
                            {
                                if (TJAPlayer3.ConfigIni.nPlayerCount > 1)
                                {
                                    TJAPlayer3.Skin.sound変更音.t再生する();
                                    C共通.bToggleBoolian(ref TJAPlayer3.ConfigIni.b太鼓パートAutoPlay2P);
                                }
                            }
                            else
                            {
                                string favPath = this.str現在の譜面パス();
                                if (favPath != null)
                                {
                                    TJAPlayer3.Skin.sound変更音.t再生する();
                                    this.SongLists.ToggleFavorite(favPath);
                                }
                            }
                        }
                        #endregion
                        #region [ F8 曲検索 ]
                        if (!this.b難易度選択中 && TJAPlayer3.Input管理.Keyboard.bキーが押された((int)SlimDX.DirectInput.Key.F8))
                        {
                            TJAPlayer3.Skin.sound変更音.t再生する();
                            this.bSearchMode = !this.bSearchMode;
                            if (!this.bSearchMode) this.t検索ジャンプ();
                        }
                        if (this.bSearchMode)
                        {
                            if (TJAPlayer3.Input管理.Keyboard.bキーが押された((int)SlimDX.DirectInput.Key.Backspace) && this.strSearchQuery.Length > 0)
                                this.strSearchQuery = this.strSearchQuery.Substring(0, this.strSearchQuery.Length - 1);
                            if (TJAPlayer3.Input管理.Keyboard.bキーが押された((int)SlimDX.DirectInput.Key.Return))
                            {
                                this.bSearchMode = false;
                                this.t検索ジャンプ();
                            }
                            for (char c = 'A'; c <= 'Z'; c++)
                            {
                                var key = (SlimDX.DirectInput.Key)Enum.Parse(typeof(SlimDX.DirectInput.Key), c.ToString());
                                if (TJAPlayer3.Input管理.Keyboard.bキーが押された((int)key)) this.strSearchQuery += c;
                            }
                            for (int d = 0; d <= 9; d++)
                            {
                                var key = (SlimDX.DirectInput.Key)Enum.Parse(typeof(SlimDX.DirectInput.Key), "D" + d);
                                if (TJAPlayer3.Input管理.Keyboard.bキーが押された((int)key)) this.strSearchQuery += d.ToString();
                            }
                            if (TJAPlayer3.Input管理.Keyboard.bキーが押された((int)SlimDX.DirectInput.Key.Space)) this.strSearchQuery += " ";
                        }
                        #endregion
                        #region [ F5 スーパーハード ]
                        if ( TJAPlayer3.Input管理.Keyboard.bキーが押された( (int) SlimDX.DirectInput.Key.F5 ) )
						{
							TJAPlayer3.Skin.sound変更音.t再生する();
                            C共通.bToggleBoolian( ref TJAPlayer3.ConfigIni.bSuperHard );
						}
						#endregion
						#region [ F6 SCROLL ]
						if ( TJAPlayer3.Input管理.Keyboard.bキーが押された( (int) SlimDX.DirectInput.Key.F6 ) )
						{
							TJAPlayer3.Skin.sound変更音.t再生する();
                            TJAPlayer3.ConfigIni.bスクロールモードを上書き = true;
                            switch( (int)TJAPlayer3.ConfigIni.eScrollMode )
                            {
                                case 0:
                                    TJAPlayer3.ConfigIni.eScrollMode = EScrollMode.BMSCROLL;
                                    break;
                                case 1:
                                    TJAPlayer3.ConfigIni.eScrollMode = EScrollMode.HBSCROLL;
                                    break;
                                case 2:
                                    TJAPlayer3.ConfigIni.eScrollMode = EScrollMode.Normal;
                                    TJAPlayer3.ConfigIni.bスクロールモードを上書き = false;
                                    break;
                            }
						}
                        #endregion
                        #region F7 ゲージモード
                        if (TJAPlayer3.Input管理.Keyboard.bキーが押された((int)SlimDX.DirectInput.Key.F7))
                        {
                            TJAPlayer3.Skin.sound変更音.t再生する();
                            TJAPlayer3.ConfigIni.bゲージモードを上書き = true;
                            switch ((int)TJAPlayer3.ConfigIni.eGaugeMode)
                            {
                                case 0:
                                    TJAPlayer3.ConfigIni.eGaugeMode = EGaugeMode.Groove;
                                    break;
                                case 1:
                                    TJAPlayer3.ConfigIni.eGaugeMode = EGaugeMode.Hard;
                                    break;
                                case 2:
                                    TJAPlayer3.ConfigIni.eGaugeMode = EGaugeMode.ExHard;
                                    break;
                                case 3:
                                    TJAPlayer3.ConfigIni.eGaugeMode = EGaugeMode.Normal;
                                    TJAPlayer3.ConfigIni.bゲージモードを上書き = false;
                                    break;
                            }
                        }
                        #endregion

                        if ( this.b段位選択中 )
                        {
                            if (TJAPlayer3.Input管理.Keyboard.bキーが押された((int)SlimDX.DirectInput.Key.Escape))
                            {
                                this.b段位選択中 = false;
                                TJAPlayer3.Skin.sound取消音.t再生する();
                            }
                            else
                            {
                                if (this.list段位 != null && this.list段位.Count > 0)
                                {
                                    if (TJAPlayer3.Pad.b押された(E楽器パート.DRUMS, Eパッド.LBlue)
                                        || TJAPlayer3.Input管理.Keyboard.bキーが押された((int)SlimDX.DirectInput.Key.UpArrow)
                                        || TJAPlayer3.Input管理.Keyboard.bキーが押された((int)SlimDX.DirectInput.Key.LeftArrow))
                                        this.n段位カーソル = (this.n段位カーソル + this.list段位.Count - 1) % this.list段位.Count;
                                    if (TJAPlayer3.Pad.b押された(E楽器パート.DRUMS, Eパッド.RBlue)
                                        || TJAPlayer3.Input管理.Keyboard.bキーが押された((int)SlimDX.DirectInput.Key.DownArrow)
                                        || TJAPlayer3.Input管理.Keyboard.bキーが押された((int)SlimDX.DirectInput.Key.RightArrow))
                                        this.n段位カーソル = (this.n段位カーソル + 1) % this.list段位.Count;
                                }
                                if (TJAPlayer3.Pad.b押されたDGB(Eパッド.Decide)
                                    || TJAPlayer3.Pad.b押されたDGB(Eパッド.LRed)
                                    || TJAPlayer3.Pad.b押されたDGB(Eパッド.RRed)
                                    || (TJAPlayer3.ConfigIni.bEnterがキー割り当てのどこにも使用されていない
                                        && TJAPlayer3.Input管理.Keyboard.bキーが押された((int)SlimDX.DirectInput.Key.Return)))
                                    this.t段位決定();
                            }
                        }
                        else if ( this.b難易度選択中 )
                        {
                            // DonkatsuBeat: difficulty cards.
                            // Ka left/right (or arrows) move, don /
                            // Enter decides, Esc goes back to songs.
                            if (TJAPlayer3.Input管理.Keyboard.bキーが押された((int)SlimDX.DirectInput.Key.Escape))
                            {
                                this.t難易度選択取消();
                            }
                            else
                            {
                                if (TJAPlayer3.Pad.b押された(E楽器パート.DRUMS, Eパッド.LBlue)
                                    || TJAPlayer3.Input管理.Keyboard.bキーが押された((int)SlimDX.DirectInput.Key.LeftArrow))
                                    this.t難易度カーソル移動(-1);
                                if (TJAPlayer3.Pad.b押された(E楽器パート.DRUMS, Eパッド.RBlue)
                                    || TJAPlayer3.Input管理.Keyboard.bキーが押された((int)SlimDX.DirectInput.Key.RightArrow))
                                    this.t難易度カーソル移動(+1);
                                if (TJAPlayer3.Pad.b押されたDGB(Eパッド.Decide)
                                    || TJAPlayer3.Pad.b押されたDGB(Eパッド.LRed)
                                    || TJAPlayer3.Pad.b押されたDGB(Eパッド.RRed)
                                    || (TJAPlayer3.ConfigIni.bEnterがキー割り当てのどこにも使用されていない
                                        && TJAPlayer3.Input管理.Keyboard.bキーが押された((int)SlimDX.DirectInput.Key.Return)))
                                    this.t難易度決定();
                            }
                        }
                        else if ( this.act曲リスト.r現在選択中の曲 != null )
						{
                            #region [ Decide ]
                            if ((TJAPlayer3.Pad.b押されたDGB(Eパッド.Decide) || (TJAPlayer3.Pad.b押されたDGB(Eパッド.LRed) || TJAPlayer3.Pad.b押されたDGB(Eパッド.RRed)) ||
                                    ((TJAPlayer3.ConfigIni.bEnterがキー割り当てのどこにも使用されていない && TJAPlayer3.Input管理.Keyboard.bキーが押された((int)SlimDX.DirectInput.Key.Return)))))
                            {
                                if (this.act曲リスト.r現在選択中の曲 != null)
                                {
                                    switch (this.act曲リスト.r現在選択中の曲.eノード種別)
                                    {
                                        case C曲リストノード.Eノード種別.SCORE:
                                            if (TJAPlayer3.Skin.sound曲決定音.b読み込み成功)
                                                TJAPlayer3.Skin.sound曲決定音.t再生する();
                                            else
                                                TJAPlayer3.Skin.sound決定音.t再生する();

                                            this.t難易度選択開始();
                                            break;
                                        case C曲リストノード.Eノード種別.BOX:
                                            {
                                                TJAPlayer3.Skin.sound決定音.t再生する();
                                                bool bNeedChangeSkin = this.act曲リスト.tBOXに入る();
                                                if (bNeedChangeSkin)
                                                {
                                                    this.eフェードアウト完了時の戻り値 = E戻り値.スキン変更;
                                                    base.eフェーズID = Eフェーズ.選曲_NowLoading画面へのフェードアウト;
                                                }
                                            }
                                            break;
                                        case C曲リストノード.Eノード種別.BACKBOX:
                                            {
                                                TJAPlayer3.Skin.sound取消音.t再生する();
                                                bool bNeedChangeSkin = this.act曲リスト.tBOXを出る();
                                                if (bNeedChangeSkin)
                                                {
                                                    this.eフェードアウト完了時の戻り値 = E戻り値.スキン変更;
                                                    base.eフェーズID = Eフェーズ.選曲_NowLoading画面へのフェードアウト;
                                                }
                                            }
                                            break;
                                        case C曲リストノード.Eノード種別.RANDOM:
                                            if (TJAPlayer3.Skin.sound曲決定音.b読み込み成功)
                                                TJAPlayer3.Skin.sound曲決定音.t再生する();
                                            else
                                                TJAPlayer3.Skin.sound決定音.t再生する();
                                            this.t曲をランダム選択する();
                                            break;
                                        //case C曲リストノード.Eノード種別.DANI:
                                        //    if (CDTXMania.Skin.sound段位移動.b読み込み成功)
                                        //        CDTXMania.Skin.sound段位移動.t再生する();
                                        //    else
                                        //        CDTXMania.Skin.sound段位移動.t再生する();
                                        //    this.X();
                                        //    break;
                                    }
                                }
                            }
                            #endregion
                            #region [ Up ]
                            this.ctキー反復用.Up.tキー反復( TJAPlayer3.Input管理.Keyboard.bキーが押されている( (int) SlimDX.DirectInput.Key.LeftArrow ), new CCounter.DGキー処理( this.tカーソルを上へ移動する ) );
							//this.ctキー反復用.Up.tキー反復( CDTXMania.Input管理.Keyboard.bキーが押されている( (int) SlimDX.DirectInput.Key.UpArrow ) || CDTXMania.Input管理.Keyboard.bキーが押されている( (int) SlimDX.DirectInput.Key.LeftArrow ), new CCounter.DGキー処理( this.tカーソルを上へ移動する ) );
							if ( TJAPlayer3.Pad.b押された( E楽器パート.DRUMS, Eパッド.LBlue ) )
							{
								this.tカーソルを上へ移動する();
							}
							#endregion
							#region [ Down ]
							this.ctキー反復用.Down.tキー反復( TJAPlayer3.Input管理.Keyboard.bキーが押されている( (int) SlimDX.DirectInput.Key.RightArrow ), new CCounter.DGキー処理( this.tカーソルを下へ移動する ) );
							//this.ctキー反復用.Down.tキー反復( CDTXMania.Input管理.Keyboard.bキーが押されている( (int) SlimDX.DirectInput.Key.DownArrow ) || CDTXMania.Input管理.Keyboard.bキーが押されている( (int) SlimDX.DirectInput.Key.RightArrow ), new CCounter.DGキー処理( this.tカーソルを下へ移動する ) );
							if ( TJAPlayer3.Pad.b押された( E楽器パート.DRUMS, Eパッド.RBlue ) )
							{
								this.tカーソルを下へ移動する();
							}
							#endregion
							#region [ Upstairs ]
							if ( ( ( this.act曲リスト.r現在選択中の曲 != null ) && ( this.act曲リスト.r現在選択中の曲.r親ノード != null ) ) && ( TJAPlayer3.Pad.b押された( E楽器パート.DRUMS, Eパッド.FT ) || TJAPlayer3.Pad.b押されたGB( Eパッド.Cancel ) ) )
							{
								this.actPresound.tサウンド停止();
								TJAPlayer3.Skin.sound取消音.t再生する();
								this.act曲リスト.tBOXを出る();
								this.t選択曲変更通知();
							}
							#endregion
							#region [ BDx2: 簡易CONFIG ]
                            if( TJAPlayer3.Input管理.Keyboard.bキーが押された( (int) SlimDX.DirectInput.Key.Space ) )
                            {
							    TJAPlayer3.Skin.sound変更音.t再生する();
								this.actSortSongs.tActivatePopupMenu( E楽器パート.DRUMS, ref this.act曲リスト );
                            }
							#endregion
							#region [ HHx2: 難易度変更 ]
							if ( TJAPlayer3.Pad.b押された( E楽器パート.DRUMS, Eパッド.HH ) || TJAPlayer3.Pad.b押された( E楽器パート.DRUMS, Eパッド.HHO ) )
							{	// [HH]x2 難易度変更
								CommandHistory.Add( E楽器パート.DRUMS, EパッドFlag.HH );
								EパッドFlag[] comChangeDifficulty = new EパッドFlag[] { EパッドFlag.HH, EパッドFlag.HH };
								if ( CommandHistory.CheckCommand( comChangeDifficulty, E楽器パート.DRUMS ) )
								{
									Debug.WriteLine( "ドラムス難易度変更" );
									this.act曲リスト.t難易度レベルをひとつ進める();
									TJAPlayer3.Skin.sound変更音.t再生する();
								}
							}
							#endregion
							#region [ 上: 難易度変更(上) ]
							if( TJAPlayer3.Input管理.Keyboard.bキーが押された( (int) SlimDX.DirectInput.Key.UpArrow ) )
							{
								if( CCabinet.IsNijiiro )
								{
									// Nijiiro list is vertical: arrow moves.
									this.tカーソルを上へ移動する();
								}
								else
								{
									Debug.WriteLine( "ドラムス難易度変更" );
                                    this.act曲リスト.t難易度レベルをひとつ進める();
									TJAPlayer3.Skin.sound変更音.t再生する();
								}
							}
							#endregion
							#region [ 下: 難易度変更(下) ]
							if( TJAPlayer3.Input管理.Keyboard.bキーが押された( (int) SlimDX.DirectInput.Key.DownArrow ) )
							{
								if( CCabinet.IsNijiiro )
								{
									// Nijiiro list is vertical: arrow moves.
									this.tカーソルを下へ移動する();
								}
								else
								{
									Debug.WriteLine( "ドラムス難易度変更" );
                                    this.act曲リスト.t難易度レベルをひとつ戻す();
									TJAPlayer3.Skin.sound変更音.t再生する();
								}
							}
							#endregion
						}
					}

				    #region [ [ & ] Sound Group Level ]
				    KeyboardSoundGroupLevelControlHandler.Handle(
				        TJAPlayer3.Input管理.Keyboard, TJAPlayer3.SoundGroupLevelController, TJAPlayer3.Skin, true);
				    #endregion

				    #region [ Ctrl-1 through Ctrl-5 Song Rating ]
				    SongRatingControlHandler.Handle(
				        TJAPlayer3.Input管理.Keyboard, act曲リスト, TJAPlayer3.EnumSongs);
				    #endregion

					this.actSortSongs.t進行描画();
					this.actQuickConfig.t進行描画();
				}
                //------------------------------
                //if (this.act難易度選択画面.bIsDifficltSelect)
                //{

                //    if (this.ctDiffSelect移動待ち.n現在の値 == this.ctDiffSelect移動待ち.n終了値)
                //    {
                //        this.act難易度選択画面.On進行描画();
                //        CDTXMania.act文字コンソール.tPrint(0, 0, C文字コンソール.Eフォント種別.赤, "NowStage:DifficltSelect");
                //    }
                //    CDTXMania.act文字コンソール.tPrint(0, 16, C文字コンソール.Eフォント種別.赤, "Count:" + this.ctDiffSelect移動待ち.n現在の値);
                //}
                //------------------------------
				switch ( base.eフェーズID )
				{
					case CStage.Eフェーズ.共通_フェードイン:
						if( this.actFIFO.On進行描画() != 0 )
						{
							base.eフェーズID = CStage.Eフェーズ.共通_通常状態;
						}
						break;

					case CStage.Eフェーズ.共通_フェードアウト:
						if( this.actFIFO.On進行描画() == 0 )
						{
							break;
						}
						return (int) this.eフェードアウト完了時の戻り値;

					case CStage.Eフェーズ.選曲_結果画面からのフェードイン:
						if( this.actFIfrom結果画面.On進行描画() != 0 )
						{
							base.eフェーズID = CStage.Eフェーズ.共通_通常状態;
						}
						break;

					case CStage.Eフェーズ.選曲_NowLoading画面へのフェードアウト:
						if( this.actFOtoNowLoading.On進行描画() == 0 )
						{
							break;
						}
						return (int) this.eフェードアウト完了時の戻り値;
				}
			}
			return 0;
		}
		public enum E戻り値 : int
		{
			継続,
			タイトルに戻る,
			選曲した,
			オプション呼び出し,
			コンフィグ呼び出し,
			スキン変更
		}
		

		// その他

		#region [ private ]
		//-----------------
		[StructLayout( LayoutKind.Sequential )]
		private struct STキー反復用カウンタ
		{
			public CCounter Up;
			public CCounter Down;
			public CCounter R;
			public CCounter B;
			public CCounter this[ int index ]
			{
				get
				{
					switch( index )
					{
						case 0:
							return this.Up;

						case 1:
							return this.Down;

						case 2:
							return this.R;

						case 3:
							return this.B;
					}
					throw new IndexOutOfRangeException();
				}
				set
				{
					switch( index )
					{
						case 0:
							this.Up = value;
							return;

						case 1:
							this.Down = value;
							return;

						case 2:
							this.R = value;
							return;

						case 3:
							this.B = value;
							return;
					}
					throw new IndexOutOfRangeException();
				}
			}
		}
		private CActFIFOBlack actFIFO;
		private CActFIFOBlack actFIfrom結果画面;
		//private CActFIFOBlack actFOtoNowLoading;
        private CActFIFOStart actFOtoNowLoading;
		private CActSelectInformation actInformation;
		private CActSelectPreimageパネル actPreimageパネル;
		public CActSelectPresound actPresound;
		private CActオプションパネル actオプションパネル;
		private CActSelectステータスパネル actステータスパネル;
		public CActSelect演奏履歴パネル act演奏履歴パネル;
		public CActSelect曲リスト act曲リスト;
		private CActSelectShowCurrentPosition actShowCurrentPosition;
        private CActSelect難易度選択画面 act難易度選択画面;

		public CActSortSongs actSortSongs;
		private CActSelectQuickConfig actQuickConfig;

                private int nGenreBack;
		private bool bBGM再生済み;
		private STキー反復用カウンタ ctキー反復用;
		public CCounter ct登場時アニメ用共通;
		private CCounter ct背景スクロール用タイマー;
		private E戻り値 eフェードアウト完了時の戻り値;
		//private CTexture tx下部パネル;
		//private CTexture tx上部パネル;
		//private CTexture tx背景;
  //      private CTexture[] txジャンル別背景 = new CTexture[9];
  //      private CTexture[] tx難易度別背景 = new CTexture[5];
  //      private CTexture tx難易度名;
  //      private CTexture tx下部テキスト;
        private CCounter ctDiffSelect移動待ち;

		private struct STCommandTime		// #24063 2011.1.16 yyagi コマンド入力時刻の記録用
		{
			public E楽器パート eInst;		// 使用楽器
			public EパッドFlag ePad;		// 押されたコマンド(同時押しはOR演算で列挙する)
			public long time;				// コマンド入力時刻
		}
		private class CCommandHistory		// #24063 2011.1.16 yyagi コマンド入力履歴を保持_確認するクラス
		{
			readonly int buffersize = 16;
			private List<STCommandTime> stct;

			public CCommandHistory()		// コンストラクタ
			{
				stct = new List<STCommandTime>( buffersize );
			}

			/// <summary>
			/// コマンド入力履歴へのコマンド追加
			/// </summary>
			/// <param name="_eInst">楽器の種類</param>
			/// <param name="_ePad">入力コマンド(同時押しはOR演算で列挙すること)</param>
			public void Add( E楽器パート _eInst, EパッドFlag _ePad )
			{
				STCommandTime _stct = new STCommandTime {
					eInst = _eInst,
					ePad = _ePad,
					time = TJAPlayer3.Timer.n現在時刻
				};

				if ( stct.Count >= buffersize )
				{
					stct.RemoveAt( 0 );
				}
				stct.Add(_stct);
//Debug.WriteLine( "CMDHIS: 楽器=" + _stct.eInst + ", CMD=" + _stct.ePad + ", time=" + _stct.time );
			}

			/// <summary>
			/// コマンド入力に成功しているか調べる
			/// </summary>
			/// <param name="_ePad">入力が成功したか調べたいコマンド</param>
			/// <param name="_eInst">対象楽器</param>
			/// <returns>コマンド入力成功時true</returns>
			public bool CheckCommand( EパッドFlag[] _ePad, E楽器パート _eInst)
			{
				int targetCount = _ePad.Length;
				int stciCount = stct.Count;
				if ( stciCount < targetCount )
				{
//Debug.WriteLine("NOT start checking...stciCount=" + stciCount + ", targetCount=" + targetCount);
					return false;
				}

				long curTime = TJAPlayer3.Timer.n現在時刻;
//Debug.WriteLine("Start checking...targetCount=" + targetCount);
				for ( int i = targetCount - 1, j = stciCount - 1; i >= 0; i--, j-- )
				{
					if ( _ePad[ i ] != stct[ j ].ePad )
					{
//Debug.WriteLine( "CMD解析: false targetCount=" + targetCount + ", i=" + i + ", j=" + j + ": ePad[]=" + _ePad[i] + ", stci[j] = " + stct[j].ePad );
						return false;
					}
					if ( stct[ j ].eInst != _eInst )
					{
//Debug.WriteLine( "CMD解析: false " + i );
						return false;
					}
					if ( curTime - stct[ j ].time > 500 )
					{
//Debug.WriteLine( "CMD解析: false " + i + "; over 500ms" );
						return false;
					}
					curTime = stct[ j ].time;
				}

//Debug.Write( "CMD解析: 成功!(" + _ePad.Length + ") " );
//for ( int i = 0; i < _ePad.Length; i++ ) Debug.Write( _ePad[ i ] + ", " );
//Debug.WriteLine( "" );
				//stct.RemoveRange( 0, targetCount );			// #24396 2011.2.13 yyagi 
				stct.Clear();									// #24396 2011.2.13 yyagi Clear all command input history in case you succeeded inputting some command

				return true;
			}
		}
		private CCommandHistory CommandHistory;

		private void tカーソルを下へ移動する()
		{
			TJAPlayer3.Skin.soundカーソル移動音.t再生する();
			this.act曲リスト.t次に移動();
			this.dt選曲タイマー開始 = DateTime.Now;
			this.dtカード移動時刻 = DateTime.Now;
			this.nカード移動方向 = +1;
		}
		private void tカーソルを上へ移動する()
		{
			TJAPlayer3.Skin.soundカーソル移動音.t再生する();
			this.act曲リスト.t前に移動();
			this.dt選曲タイマー開始 = DateTime.Now;
			this.dtカード移動時刻 = DateTime.Now;
			this.nカード移動方向 = -1;
		}
		private void t曲をランダム選択する()
		{
			C曲リストノード song = this.act曲リスト.r現在選択中の曲;
			if( ( song.stackランダム演奏番号.Count == 0 ) || ( song.listランダム用ノードリスト == null ) )
			{
				if( song.listランダム用ノードリスト == null )
				{
					song.listランダム用ノードリスト = this.t指定された曲が存在する場所の曲を列挙する_子リスト含む( song );
				}
				int count = song.listランダム用ノードリスト.Count;
				if( count == 0 )
				{
					return;
				}
				int[] numArray = new int[ count ];
				for( int i = 0; i < count; i++ )
				{
					numArray[ i ] = i;
				}
				for( int j = 0; j < ( count * 1.5 ); j++ )
				{
					int index = TJAPlayer3.Random.Next( count );
					int num5 = TJAPlayer3.Random.Next( count );
					int num6 = numArray[ num5 ];
					numArray[ num5 ] = numArray[ index ];
					numArray[ index ] = num6;
				}
				for( int k = 0; k < count; k++ )
				{
					song.stackランダム演奏番号.Push( numArray[ k ] );
				}
				if( TJAPlayer3.ConfigIni.bLogDTX詳細ログ出力 )
				{
					StringBuilder builder = new StringBuilder( 0x400 );
					builder.Append( string.Format( "ランダムインデックスリストを作成しました: {0}曲: ", song.stackランダム演奏番号.Count ) );
					for( int m = 0; m < count; m++ )
					{
						builder.Append( string.Format( "{0} ", numArray[ m ] ) );
					}
					Trace.TraceInformation( builder.ToString() );
				}
			}
			this.r確定された曲 = song.listランダム用ノードリスト[ song.stackランダム演奏番号.Pop() ];
			this.n確定された曲の難易度 = this.act曲リスト.n現在のアンカ難易度レベルに最も近い難易度レベルを返す( this.r確定された曲 );
			this.r確定されたスコア = this.r確定された曲.arスコア[ this.n確定された曲の難易度 ];
            this.str確定された曲のジャンル = this.r確定された曲.strジャンル;
			this.eフェードアウト完了時の戻り値 = E戻り値.選曲した;
			this.actFOtoNowLoading.tフェードアウト開始();					// #27787 2012.3.10 yyagi 曲決定時の画面フェードアウトの省略
			base.eフェーズID = CStage.Eフェーズ.選曲_NowLoading画面へのフェードアウト;
			if( TJAPlayer3.ConfigIni.bLogDTX詳細ログ出力 )
			{
				int[] numArray2 = song.stackランダム演奏番号.ToArray();
				StringBuilder builder2 = new StringBuilder( 0x400 );
				builder2.Append( "ランダムインデックスリスト残り: " );
				if( numArray2.Length > 0 )
				{
					for( int n = 0; n < numArray2.Length; n++ )
					{
						builder2.Append( string.Format( "{0} ", numArray2[ n ] ) );
					}
				}
				else
				{
					builder2.Append( "(なし)" );
				}
				Trace.TraceInformation( builder2.ToString() );
			}
			TJAPlayer3.Skin.bgm選曲画面.t停止する();
		}

		private void t曲を選択する()
		{
            t曲を選択する(this.act曲リスト.n現在選択中の曲の現在の難易度レベル);
		}

		public void t曲を選択する( int nCurrentLevel )
		{
			this.r確定された曲 = this.act曲リスト.r現在選択中の曲;
			this.r確定されたスコア = this.act曲リスト.r現在選択中のスコア;
			this.n確定された曲の難易度 = nCurrentLevel;
            this.str確定された曲のジャンル = this.r確定された曲.strジャンル;
            if ( ( this.r確定された曲 != null ) && ( this.r確定されたスコア != null ) )
			{
				this.eフェードアウト完了時の戻り値 = E戻り値.選曲した;
				this.actFOtoNowLoading.tフェードアウト開始();				// #27787 2012.3.10 yyagi 曲決定時の画面フェードアウトの省略
				base.eフェーズID = CStage.Eフェーズ.選曲_NowLoading画面へのフェードアウト;
			}

			TJAPlayer3.Skin.bgm選曲画面.t停止する();
		}
		private List<C曲リストノード> t指定された曲が存在する場所の曲を列挙する_子リスト含む( C曲リストノード song )
		{
			List<C曲リストノード> list = new List<C曲リストノード>();
			song = song.r親ノード;
			if( ( song == null ) && ( TJAPlayer3.Songs管理.list曲ルート.Count > 0 ) )
			{
				foreach( C曲リストノード c曲リストノード in TJAPlayer3.Songs管理.list曲ルート )
				{
					if( ( c曲リストノード.eノード種別 == C曲リストノード.Eノード種別.SCORE ) || ( c曲リストノード.eノード種別 == C曲リストノード.Eノード種別.SCORE_MIDI ) )
					{
						list.Add( c曲リストノード );
					}
					if( ( c曲リストノード.list子リスト != null ) && TJAPlayer3.ConfigIni.bランダムセレクトで子BOXを検索対象とする )
					{
						this.t指定された曲の子リストの曲を列挙する_孫リスト含む( c曲リストノード, ref list );
					}
				}
				return list;
			}
			this.t指定された曲の子リストの曲を列挙する_孫リスト含む( song, ref list );
			return list;
		}
		private void t指定された曲の子リストの曲を列挙する_孫リスト含む( C曲リストノード r親, ref List<C曲リストノード> list )
		{
			if( ( r親 != null ) && ( r親.list子リスト != null ) )
			{
				foreach( C曲リストノード c曲リストノード in r親.list子リスト )
				{
					if( ( c曲リストノード.eノード種別 == C曲リストノード.Eノード種別.SCORE ) || ( c曲リストノード.eノード種別 == C曲リストノード.Eノード種別.SCORE_MIDI ) )
					{
						list.Add( c曲リストノード );
					}
					if( ( c曲リストノード.list子リスト != null ) && TJAPlayer3.ConfigIni.bランダムセレクトで子BOXを検索対象とする )
					{
						this.t指定された曲の子リストの曲を列挙する_孫リスト含む( c曲リストノード, ref list );
					}
				}
			}
		}

		//-----------------
		#endregion
    }
}
