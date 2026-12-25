using System;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Threading;
using System.Diagnostics;
using System.Windows.Forms;
using System.IO;
using TJAPlayer3.ErrorReporting;
using TJAPlayer3.Updates;

namespace TJAPlayer3
{
	internal class Program
	{
		#region [ 二重起動チェック、DLL存在チェック ]
		//-----------------------------
		private static Mutex mutex二重起動防止用;

		private static bool tDLLの存在チェック( string strDll名, string str存在しないときに表示するエラー文字列jp, string str存在しないときに表示するエラー文字列en, bool bLoadDllCheck )
		{
			string str存在しないときに表示するエラー文字列 = ( CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "ja" ) ?
				str存在しないときに表示するエラー文字列jp : str存在しないときに表示するエラー文字列en;
			if ( bLoadDllCheck )
			{
				IntPtr hModule = LoadLibrary( strDll名 );		// 実際にLoadDll()してチェックする
				if ( hModule == IntPtr.Zero )
				{
					MessageBox.Show( str存在しないときに表示するエラー文字列, "DTXMania runtime error", MessageBoxButtons.OK, MessageBoxIcon.Hand );
					return false;
				}
				FreeLibrary( hModule );
			}
			else
			{													// 単純にファイルの存在有無をチェックするだけ (プロジェクトで「参照」していたり、アンマネージドなDLLが暗黙リンクされるものはこちら)
				string path = Path.Combine( System.IO.Directory.GetCurrentDirectory(), strDll名 );
				if ( !File.Exists( path ) )
				{
					MessageBox.Show( str存在しないときに表示するエラー文字列, "DTXMania runtime error", MessageBoxButtons.OK, MessageBoxIcon.Hand );
					return false;
				}
			}
			return true;
		}

		#region [DllImport]
		[DllImport( "kernel32", CharSet = CharSet.Unicode, SetLastError = true )]
		internal static extern void FreeLibrary( IntPtr hModule );

		[DllImport( "kernel32", CharSet = CharSet.Unicode, SetLastError = true )]
		internal static extern IntPtr LoadLibrary( string lpFileName );
		#endregion
		//-----------------------------
		#endregion

        [STAThread]
        private static void Main()
        {
            ErrorReporter.WithErrorReporting(MainImpl);
        }

        private static void MainImpl()
		{
            // CowTaiko pack tool:
            //   TJAPlayer3.exe --cowpack-create <folder> <output.cowpack>
            //   TJAPlayer3.exe --cowpack-list <pack.cowpack>
            // Runs without starting the game (no mutex / DLL checks).
            string[] args = Environment.GetCommandLineArgs();
            if (args.Length >= 2 && args[1] == "--cowpack-create")
            {
                if (args.Length < 4)
                {
                    MessageBox.Show("Usage: --cowpack-create <folder> <output.cowpack>",
                        "CowTaiko cowpack");
                    return;
                }
                try
                {
                    int songs = Common.CCowPack.CreateFromFolder(args[2], args[3]);
                    MessageBox.Show(
                        string.Format("Created {0} ({1} songs)", args[3], songs),
                        "CowTaiko cowpack");
                }
                catch (Exception ex)
                {
                    MessageBox.Show(ex.ToString(), "CowTaiko cowpack: create failed");
                }
                return;
            }
            if (args.Length >= 2 && args[1] == "--cowpack-list")
            {
                if (args.Length < 3)
                {
                    MessageBox.Show("Usage: --cowpack-list <pack.cowpack>",
                        "CowTaiko cowpack");
                    return;
                }
                try
                {
                    var pack = Common.CCowPack.Load(args[2]);
                    var sb = new System.Text.StringBuilder();
                    sb.AppendLine(string.Format("{0} songs", pack.Songs.Count));
                    foreach (var song in pack.Songs) sb.AppendLine(song.Tja);
                    MessageBox.Show(sb.ToString(), "CowTaiko cowpack");
                }
                catch (Exception ex)
                {
                    MessageBox.Show(ex.ToString(), "CowTaiko cowpack: list failed");
                }
                return;
            }

            // CowTaiko ESE sync tool:
            //   TJAPlayer3.exe --ese-sync [--quiet] [--dry-run]
            //                             [--source <path>] [--dest <path>]
            // Syncs the ESE folder the user fetched with ESEManager
            // into the ESE\\ junction view. Downloads nothing.
            // --quiet is for Task Scheduler (log only, no dialog).
            if (args.Length >= 2 && args[1] == "--ese-sync")
            {
                bool quiet = false, dryRun = false;
                string eseSource = null, eseDest = null;
                for (int i = 2; i < args.Length; i++)
                {
                    if (args[i] == "--quiet") quiet = true;
                    else if (args[i] == "--dry-run") dryRun = true;
                    else if (args[i] == "--source" && i + 1 < args.Length) eseSource = args[++i];
                    else if (args[i] == "--dest" && i + 1 < args.Length) eseDest = args[++i];
                }
                try
                {
                    var r = Common.CEseSync.RunFromCommandLine(eseSource, eseDest, dryRun);
                    if (!quiet)
                        MessageBox.Show(r.Summary() +
                            (r.LogPath != null ? "\nLog: " + r.LogPath : ""),
                            "CowTaiko ESE sync");
                }
                catch (Exception ex)
                {
                    if (!quiet)
                        MessageBox.Show(ex.ToString(), "CowTaiko ESE sync: failed");
                }
                return;
            }

            // CowTaiko: throttled ESE sync check on startup (background).
            Common.CEseSync.RunStartupCheckInBackground();

            // DonkatsuBeat: update check disabled (fork; no upstream update dialog).
            // UpdateChecker.CheckForAndOfferUpdate();

			mutex二重起動防止用 = new Mutex( false, "DTXManiaMutex" );

			if ( mutex二重起動防止用.WaitOne( 0, false ) )
			{
				string newLine = Environment.NewLine;
				bool bDLLnotfound = false;

				Trace.WriteLine( "Current Directory: " + Environment.CurrentDirectory );
				Trace.WriteLine( "EXEのあるフォルダ: " + Path.GetDirectoryName( Application.ExecutablePath ) );

                Thread.CurrentThread.CurrentCulture = CultureInfo.InvariantCulture;


                #region [DLLの存在チェック]
                if ( !tDLLの存在チェック( TJAPlayer3.D3DXDLL,
					TJAPlayer3.D3DXDLL + " が存在しません。" + newLine + "DirectX Redist フォルダの DXSETUP.exe を実行し、" + newLine + "必要な DirectX ランタイムをインストールしてください。",
					TJAPlayer3.D3DXDLL + " is not found." + newLine + "Please execute DXSETUP.exe in \"DirectX Redist\" folder, to install DirectX runtimes required for DTXMania.",
					true
					) ) bDLLnotfound = true;
                #endregion
				if ( !bDLLnotfound )
				{
#if DEBUG && TEST_ENGLISH
					Thread.CurrentThread.CurrentCulture = new CultureInfo( "en-US" );
#endif

                    using (var mania = new TJAPlayer3())
                    {
                        mania.Run();
                    }

					Trace.WriteLine( "" );
					Trace.WriteLine( "遊んでくれてありがとう！" );

					if ( Trace.Listeners.Count > 1 )
						Trace.Listeners.RemoveAt( 1 );
				}

				// BEGIN #24615 2011.03.09 from: Mutex.WaitOne() が true を返した場合は、Mutex のリリースが必要である。

				mutex二重起動防止用.ReleaseMutex();
				mutex二重起動防止用 = null;

				// END #24615 2011.03.09 from
			}
		}
	}
}
