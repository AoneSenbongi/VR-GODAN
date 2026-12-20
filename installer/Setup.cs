using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Windows.Forms;

internal static class Setup
{
#if COMBINED
    private const string AppName="VR Stick Keyboards", Binary="VRStickKeyboards.exe";
#elif ROWQWERTY
    private const string AppName="VR RowQWERTY", Binary="VRRowQWERTY.exe";
#else
    private const string AppName="VR GODAN", Binary="VRGODAN.exe";
#endif
    private static string Install(string staging, string installed)
    {
        string backup = null;
        if (Directory.Exists(installed))
        {
            backup = installed + ".backup-" + Guid.NewGuid().ToString("N");
            Directory.Move(installed, backup);
        }
        try { Directory.Move(staging, installed); }
        catch
        {
            if (backup != null) Directory.Move(backup, installed);
            throw;
        }
        return backup;
    }

    [STAThread]
    private static int Main(string[] args)
    {
        bool verify = Array.IndexOf(args, "--verify-payload") >= 0;
        string staging = null;
        try
        {
            if (!verify && MessageBox.Show(
                "現在のユーザーに " + AppName + " 1.1.0-pre.1（プレリリース）をインストールしますか？",
                AppName+" Setup", MessageBoxButtons.OKCancel) != DialogResult.OK)
                return 0;
            string root = Path.Combine(Environment.GetFolderPath(
                Environment.SpecialFolder.LocalApplicationData), "Programs", AppName);
            if (verify) root = Path.GetTempPath();
            Directory.CreateDirectory(root);
            staging = Path.Combine(root, ".vr-keyboard-setup-" + Guid.NewGuid().ToString("N"));
            using (Stream payload = Assembly.GetExecutingAssembly().GetManifestResourceStream("payload.zip"))
            using (var archive = new ZipArchive(payload, ZipArchiveMode.Read))
                archive.ExtractToDirectory(staging);
            string executable = Path.Combine(staging, "dist", Binary);
            FileVersionInfo.GetVersionInfo(executable);
            if (!File.Exists(Path.Combine(staging, "dist", "input", "actions.json")))
                throw new IOException("入力設定が見つかりません。");
            if (verify)
            {
                string test = Path.Combine(staging, "update-test");
                string before = Path.Combine(test, "installed");
                string after = Path.Combine(test, "incoming");
                Directory.CreateDirectory(before);
                Directory.CreateDirectory(after);
                File.WriteAllText(Path.Combine(before, "old"), "");
                File.WriteAllText(Path.Combine(after, "new"), "");
                string backup = Install(after, before);
                if (!File.Exists(Path.Combine(before,"new")) || !File.Exists(Path.Combine(backup,"old"))) return 1;
                try { Install(after, before); return 1; }
                catch (DirectoryNotFoundException) { return File.Exists(Path.Combine(before,"new")) ? 0 : 1; }
            }
            string installed = Path.Combine(root, "1.1.0-pre.1");
            if (Directory.Exists(installed))
            {
                if (!File.Exists(Path.Combine(installed,"dist",Binary)))
                    throw new IOException("既存フォルダーの" + AppName + "を確認できません。");
                if (MessageBox.Show("" + AppName + "を終了してから更新してください。旧版をバックアップして更新しますか？",
                    AppName+" Setup", MessageBoxButtons.YesNo, MessageBoxIcon.Question,
                    MessageBoxDefaultButton.Button2) != DialogResult.Yes) return 0;
            }
            Install(staging, installed);
            staging = null;
            MessageBox.Show("インストールしました。SteamVR起動後に dist の " + Binary + " を一度開くと、自動起動が登録されます。", AppName+" Setup");
            Process.Start("explorer.exe", "\"" + Path.Combine(installed, "dist") + "\"");
            return 0;
        }
        catch (Exception error)
        {
            if (!verify) MessageBox.Show(error.Message, AppName+" Setup");
            return 1;
        }
        finally
        {
            if (staging != null && Directory.Exists(staging)) Directory.Delete(staging, true);
        }
    }
}
