using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Net.Sockets;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace KantanIpFileShare;

public sealed class MainForm : Form
{
    private readonly TextBox _myIpTextBox = new();
    private readonly TextBox _peerIpTextBox = new();
    private readonly TextBox _saveDirTextBox = new();
    private readonly ProgressBar _progressBar = new();
    private readonly ListBox _logListBox = new();

    private readonly FileReceiveServer _server;
    private readonly UpnpPortMapper _upnpPortMapper = new(FileReceiveServer.Port, "KantanIpFileShare");

    private string _receiveDir = AppPaths.DefaultReceiveDir;

    public MainForm()
    {
        AppPaths.EnsureBaseFolders();
        _receiveDir = AppSettings.LoadReceiveDir();

        _server = new FileReceiveServer(AddLogSafe, SetProgressSafe, () => _receiveDir, GetAllowedPeerIpSafe);

        Text = "かんたんIPファイル共有 v0.1";
        Width = 980;
        Height = 720;
        MinimumSize = new Size(860, 620);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Color.FromArgb(255, 244, 150);

        BuildUi();

        _myIpTextBox.Text = "取得中...";
        LoadPublicIpAsync();
        _saveDirTextBox.Text = _receiveDir;

        AddLog("起動しました。");
        AddLog($"既定の保存先: {_receiveDir}");

        try
        {
            _server.Start();
        }
        catch (Exception ex)
        {
            AddLog($"受信待ち開始に失敗: {ex.Message}");
        }

        TryOpenRouterPort();

        FormClosing += (_, _) =>
        {
            try
            {
                _upnpPortMapper.Close(AddLogSafe);
            }
            catch
            {
            }

            _server.Dispose();
        };
    }

    private void BuildUi()
    {
        Font = new Font("Yu Gothic UI", 10F);

        var borderPanel = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.FromArgb(255, 165, 0),
            Padding = new Padding(4)
        };

        Controls.Add(borderPanel);

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 6,
            Padding = new Padding(16),
            BackColor = BackColor
        };

        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 82));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 58));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 58));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 120));

        borderPanel.Controls.Add(root);

        root.Controls.Add(BuildTitlePanel(), 0, 0);
        root.Controls.Add(BuildMyIpPanel(), 0, 1);
        root.Controls.Add(BuildPeerSavePanel(), 0, 2);
        root.Controls.Add(CreateOrangeFrame(BuildDropPanel()), 0, 3);

        _progressBar.Dock = DockStyle.Fill;
        _progressBar.Minimum = 0;
        _progressBar.Maximum = 100;
        root.Controls.Add(_progressBar, 0, 4);

        _logListBox.Dock = DockStyle.Fill;
        _logListBox.BackColor = Color.White;
        _logListBox.HorizontalScrollbar = true;
        _logListBox.IntegralHeight = false;
        root.Controls.Add(CreateOrangeFrame(_logListBox), 0, 5);
    }

    private static Control CreateOrangeFrame(Control inner)
    {
        var frame = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.FromArgb(255, 165, 0),
            Padding = new Padding(2)
        };

        inner.Dock = DockStyle.Fill;
        frame.Controls.Add(inner);

        return frame;
    }

    private Control BuildTitlePanel()
    {
        var host = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = BackColor
        };

        host.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            e.Graphics.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;

            string title = "かんたんIPファイル共有 v0.1";

            using var font = new Font("Yu Gothic UI", 25F, FontStyle.Bold);
            using var path = new System.Drawing.Drawing2D.GraphicsPath();
            using var format = new StringFormat
            {
                Alignment = StringAlignment.Center,
                LineAlignment = StringAlignment.Center
            };

            var rect = new RectangleF(
                0,
                0,
                host.ClientSize.Width,
                host.ClientSize.Height
            );

            float emSize = e.Graphics.DpiY * font.SizeInPoints / 72F;

            path.AddString(
                title,
                font.FontFamily,
                (int)font.Style,
                emSize,
                rect,
                format
            );

            using var outlinePen = new Pen(Color.FromArgb(255, 140, 0), 5F)
            {
                LineJoin = System.Drawing.Drawing2D.LineJoin.Round
            };

            e.Graphics.DrawPath(outlinePen, path);
            e.Graphics.FillPath(Brushes.Black, path);
        };

        host.Resize += (_, _) => host.Invalidate();

        return host;
    }

    private static Button CreateOrangeButton(string text)
    {
        var button = new Button
        {
            Text = text,
            Dock = DockStyle.Fill,
            BackColor = Color.FromArgb(255, 165, 0),
            ForeColor = Color.Black,
            FlatStyle = FlatStyle.Flat,
            UseVisualStyleBackColor = false,
            Font = new Font("Yu Gothic UI", 10F, FontStyle.Bold),
            Margin = new Padding(4, 3, 4, 3),
            Padding = new Padding(0),
            TextAlign = ContentAlignment.MiddleCenter
        };

        button.FlatAppearance.BorderColor = Color.FromArgb(180, 120, 0);
        button.FlatAppearance.BorderSize = 1;

        return button;
    }





    private Control BuildMyIpPanel()
    {
        var panel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 6,
            RowCount = 3,
            BackColor = BackColor
        };

        panel.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
        panel.RowStyles.Add(new RowStyle(SizeType.Percent, 50));

        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 120));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 300));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 8));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 110));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 110));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        var label = new Label
        {
            Text = "自分のIP",
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            Font = new Font("Yu Gothic UI", 10F, FontStyle.Bold)
        };

        _myIpTextBox.Dock = DockStyle.Fill;
        _myIpTextBox.ReadOnly = true;
        _myIpTextBox.BackColor = Color.White;
        _myIpTextBox.Font = new Font("Consolas", 14F, FontStyle.Bold);
        _myIpTextBox.Margin = new Padding(0, 5, 3, 5);

        var copyButton = CreateOrangeButton("コピー");

        copyButton.Click += (_, _) =>
        {
            string ip = _myIpTextBox.Text.Trim();

            if (
                string.IsNullOrWhiteSpace(ip) ||
                ip == "取得中..." ||
                ip == "取得失敗" ||
                ip == "取得できませんでした"
            )
            {
                AddLog("コピーできるIPがありません。");
                return;
            }

            Clipboard.SetText(ip);
            AddLog($"自分のIPをコピーしました: {ip}");
        };

        var refreshButton = CreateOrangeButton("再取得");

        refreshButton.Click += (_, _) =>
        {
            _myIpTextBox.Text = "取得中...";
            LoadPublicIpAsync();
        };

        panel.Controls.Add(label, 0, 1);
        panel.Controls.Add(_myIpTextBox, 1, 1);
        panel.Controls.Add(copyButton, 3, 1);
        panel.Controls.Add(refreshButton, 4, 1);

        return panel;
    }

    private Control BuildPeerSavePanel()
    {
        var panel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 8,
            RowCount = 3,
            BackColor = BackColor
        };

        panel.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
        panel.RowStyles.Add(new RowStyle(SizeType.Percent, 50));

        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 120));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 220));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 8));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 98));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 22));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 8));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 154));

        var peerLabel = new Label
        {
            Text = "相手のIP",
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            Font = new Font("Yu Gothic UI", 10F, FontStyle.Bold)
        };

        _peerIpTextBox.Dock = DockStyle.Fill;
        _peerIpTextBox.PlaceholderText = "例: 192.168.1.25";
        _peerIpTextBox.Font = new Font("Consolas", 12F);
        _peerIpTextBox.Margin = new Padding(0, 6, 3, 5);

        var connectButton = CreateOrangeButton("接続");

        connectButton.Click += async (_, _) => await TestConnectAsync();

        _saveDirTextBox.Dock = DockStyle.Fill;
        _saveDirTextBox.ReadOnly = true;
        _saveDirTextBox.BackColor = Color.White;
        _saveDirTextBox.Margin = new Padding(0, 6, 3, 5);

        var saveButton = CreateOrangeButton("保存場所指定");

        saveButton.Click += (_, _) => SelectSaveDirectory();

        panel.Controls.Add(peerLabel, 0, 1);
        panel.Controls.Add(_peerIpTextBox, 1, 1);
        panel.Controls.Add(connectButton, 3, 1);
        panel.Controls.Add(_saveDirTextBox, 5, 1);
        panel.Controls.Add(saveButton, 7, 1);

        return panel;
    }

    private Control BuildDropPanel()
    {
        var panel = new Panel
        {
            Dock = DockStyle.Fill,
            AllowDrop = true,
            BackColor = Color.FromArgb(255, 255, 210),
            BorderStyle = BorderStyle.FixedSingle
        };

        var label = new Label
        {
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleCenter,
            Font = new Font("Yu Gothic UI", 20F, FontStyle.Bold),
            ForeColor = Color.FromArgb(90, 70, 0),
            Text = "ここに送信したいファイルをドラッグ＆ドロップ\n\n複数ファイルOK",
            AllowDrop = true
        };

        panel.DragEnter += DropPanel_DragEnter;
        panel.DragDrop += DropPanel_DragDrop;
        label.DragEnter += DropPanel_DragEnter;
        label.DragDrop += DropPanel_DragDrop;

        panel.Controls.Add(label);
        return panel;
    }

    private async Task TestConnectAsync()
    {
        string peerIp = _peerIpTextBox.Text.Trim();

        if (string.IsNullOrWhiteSpace(peerIp))
        {
            MessageBox.Show(
                "相手のIPアドレスを入力してください。",
                "確認",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information
            );
            return;
        }

        AddLog($"接続テスト開始: {peerIp}:{FileReceiveServer.Port}");

        try
        {
            using var client = new TcpClient();

            Task connectTask = client.ConnectAsync(peerIp, FileReceiveServer.Port);
            Task timeoutTask = Task.Delay(5000);

            Task finishedTask = await Task.WhenAny(connectTask, timeoutTask);

            if (finishedTask == timeoutTask)
            {
                AddLog("接続失敗: タイムアウトしました。");
                return;
            }

            await connectTask;

            AddLog($"接続成功: {peerIp}:{FileReceiveServer.Port}");
        }
        catch (Exception ex)
        {
            AddLog($"接続失敗: {ex.Message}");
        }
    }

    private void SelectSaveDirectory()
    {
        using var dialog = new FolderBrowserDialog
        {
            Description = "受信ファイルの保存先を選んでください。",
            SelectedPath = Directory.Exists(_receiveDir)
                ? _receiveDir
                : AppPaths.DefaultReceiveDir,
            UseDescriptionForTitle = true
        };

        if (dialog.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }

        _receiveDir = dialog.SelectedPath;
        AppSettings.SaveReceiveDir(_receiveDir);
        _saveDirTextBox.Text = _receiveDir;
        AddLog($"保存先を変更しました: {_receiveDir}");
    }

    private void DropPanel_DragEnter(object? sender, DragEventArgs e)
    {
        e.Effect = e.Data?.GetDataPresent(DataFormats.FileDrop) == true
            ? DragDropEffects.Copy
            : DragDropEffects.None;
    }

    private void DropPanel_DragDrop(object? sender, DragEventArgs e)
    {
        if (e.Data?.GetData(DataFormats.FileDrop) is not string[] paths)
        {
            return;
        }

        AddLog($"{paths.Length} 件投入されました。");

        foreach (string path in paths)
        {
            if (File.Exists(path))
            {
                AddLog($"送信キュー追加: {path}");
            }
            else if (Directory.Exists(path))
            {
                AddLog($"フォルダー投入: {path}");
                AddLog("※ フォルダー送信は後で対応します。");
            }
            else
            {
                AddLog($"不明なパス: {path}");
            }
        }

        SendFilesFromDrop(paths);
    }


    private async void SendFilesFromDrop(string[] paths)
    {
        string peerIp = _peerIpTextBox.Text.Trim();

        if (string.IsNullOrWhiteSpace(peerIp))
        {
            AddLog("相手IPを入力してからファイルをドラッグしてください。");
            return;
        }

        List<string> files = new();

        foreach (string path in paths)
        {
            if (File.Exists(path))
            {
                files.Add(path);
            }
            else if (Directory.Exists(path))
            {
                files.AddRange(Directory.GetFiles(path));
            }
        }

        if (files.Count == 0)
        {
            AddLog("送信できるファイルが見つかりませんでした。");
            return;
        }

        try
        {
            for (int i = 0; i < files.Count; i++)
            {
                string file = files[i];
                string fileName = Path.GetFileName(file);
                long fileSize = new FileInfo(file).Length;

                SetProgressSafe(0);
                AddLog($"送信開始: {fileName} / {fileSize:N0} bytes");

                await FileTransferClient.SendOneFileAsync(
                    peerIp,
                    file,
                    AddLogSafe,
                    SetProgressSafe
                );

                SetProgressSafe(100);
            }
        }
        catch (Exception ex)
        {
            AddLogSafe($"送信エラー: {ex.Message}");
        }
        finally
        {
            SetProgressSafe(0);
        }
    }
    private void TryOpenRouterPort()
    {
        Task.Run(() =>
        {
            AddLogSafe($"ルーターのポート開放を試しています: {FileReceiveServer.Port}");

            bool opened = _upnpPortMapper.Open(AddLogSafe);

            if (!opened)
            {
                AddLogSafe("UPnPポート開放なしで続行します。手動設定が必要な場合があります。");
            }
        });
    }

    private string GetAllowedPeerIpSafe()
    {
        try
        {
            if (IsDisposed)
            {
                return "";
            }

            if (_peerIpTextBox.InvokeRequired)
            {
                object? value = _peerIpTextBox.Invoke(new Func<string>(() => _peerIpTextBox.Text.Trim()));
                return value?.ToString() ?? "";
            }

            return _peerIpTextBox.Text.Trim();
        }
        catch
        {
            return "";
        }
    }
    private async void LoadPublicIpAsync()
    {
        try
        {
            string ip = await GetPublicIpAsync();

            if (IsDisposed)
            {
                return;
            }

            if (_myIpTextBox.InvokeRequired)
            {
                BeginInvoke(new Action(() =>
                {
                    _myIpTextBox.Text = ip;
                    AddLog($"自分のIPを取得しました: {ip}");
                }));
                return;
            }

            _myIpTextBox.Text = ip;
            AddLog($"自分のIPを取得しました: {ip}");
        }
        catch
        {
            if (IsDisposed)
            {
                return;
            }

            if (_myIpTextBox.InvokeRequired)
            {
                BeginInvoke(new Action(() => _myIpTextBox.Text = "取得失敗"));
                return;
            }

            _myIpTextBox.Text = "取得失敗";
        }
    }

    private static async Task<string> GetPublicIpAsync()
    {
        string[] urls =
        {
            "https://api.ipify.org",
            "https://checkip.amazonaws.com"
        };

        using var client = new System.Net.Http.HttpClient
        {
            Timeout = TimeSpan.FromSeconds(5)
        };

        foreach (string url in urls)
        {
            try
            {
                string result = (await client.GetStringAsync(url)).Trim();

                if (System.Net.IPAddress.TryParse(result, out _))
                {
                    return result;
                }
            }
            catch
            {
            }
        }

        throw new InvalidOperationException("グローバルIPを取得できませんでした。");
    }
    private void SetProgressSafe(int value)
    {
        int safeValue = Math.Max(0, Math.Min(100, value));

        if (IsDisposed)
        {
            return;
        }

        if (InvokeRequired)
        {
            BeginInvoke(() => _progressBar.Value = safeValue);
            return;
        }

        _progressBar.Value = safeValue;
    }
    private void AddLogSafe(string message)
    {
        if (IsDisposed)
        {
            return;
        }

        if (InvokeRequired)
        {
            BeginInvoke(() => AddLog(message));
            return;
        }

        AddLog(message);
    }

    private void AddLog(string message)
    {
        string line = $"[{DateTime.Now:HH:mm:ss}] {message}";
        _logListBox.Items.Add(line);
        _logListBox.TopIndex = _logListBox.Items.Count - 1;
        Debug.WriteLine(line);
    }
}










