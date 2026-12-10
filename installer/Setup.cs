using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Windows.Forms;

internal static class Setup
{
    [STAThread]
    private static int Main(string[] args)
    {
        bool verify = Array.IndexOf(args, "--verify-payload") >= 0;
        string staging = null;
        try
        {
            if (!verify && MessageBox.Show(
                "現在のユーザーに VR GODAN 1.0.0 をインストールしますか？",
                "VR GODAN Setup", MessageBoxButtons.OKCancel) != DialogResult.OK)
                return 0;
            string root = Path.Combine(Environment.GetFolderPath(
                Environment.SpecialFolder.LocalApplicationData), "Programs", "VR GODAN");
            if (verify) root = Path.GetTempPath();
            Directory.CreateDirectory(root);
            staging = Path.Combine(root, ".vr-godan-setup-" + Guid.NewGuid().ToString("N"));
            using (Stream payload = Assembly.GetExecutingAssembly().GetManifestResourceStream("payload.zip"))
            using (var archive = new ZipArchive(payload, ZipArchiveMode.Read))
                archive.ExtractToDirectory(staging);
            string executable = Path.Combine(staging, "dist", "StickKeyboard.exe");
            FileVersionInfo.GetVersionInfo(executable);
            if (!File.Exists(Path.Combine(staging, "dist", "input", "actions.json")))
                throw new IOException("入力設定が見つかりません。");
            if (verify) return 0;
            string installed = Path.Combine(root, "1.0.0");
            if (Directory.Exists(installed))
                throw new IOException("1.0.0 はインストール済みです。");
            Directory.Move(staging, installed);
            staging = null;
            MessageBox.Show("インストールしました。SteamVR起動後に dist の StickKeyboard.exe を一度開くと、自動起動が登録されます。", "VR GODAN Setup");
            Process.Start("explorer.exe", "\"" + Path.Combine(installed, "dist") + "\"");
            return 0;
        }
        catch (Exception error)
        {
            if (!verify) MessageBox.Show(error.Message, "VR GODAN Setup");
            return 1;
        }
        finally
        {
            if (staging != null && Directory.Exists(staging)) Directory.Delete(staging, true);
        }
    }
}
