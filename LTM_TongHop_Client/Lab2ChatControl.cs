
using System;
using System.Drawing;
using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace LTM_TongHop_Client
{
    public partial class Lab2ChatControl : UserControl
    {
        private TextBox txtIp, txtPort, txtUser, txtMsg;
        private ListBox lstOnline;
        private RichTextBox rtbChat;

        private Button btnConnect, btnSendRoom;
        private Button btnSendPm, btnSendServer, btnSendFile;

        private Label lblMyName;

        private TcpClient _client;
        private NetworkStream _stream;
        private Thread _thread;

        private readonly object _sendLock = new object();

        private volatile bool _connected = false;
        private string _assignedName = "";

        private const int MAX_FILE_SIZE = 20 * 1024 * 1024;
        private const int BUFFER_SIZE = 8192;
        private const int MAX_HEADER_SIZE = 8192;

        private readonly string _saveDir =
            Path.Combine(
                AppDomain.CurrentDomain.BaseDirectory,
                "ReceivedFiles"
            );

        public Lab2ChatControl()
        {
            InitializeComponent();

            Directory.CreateDirectory(_saveDir);

            BuildUi();

            SetState(false);
        }

        // ==========================================
        // 1. XAY DUNG GIAO DIEN
        // ==========================================

        private void BuildUi()
        {
            Padding = new Padding(8);

            TableLayoutPanel root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 3
            };

            root.ColumnStyles.Add(
                new ColumnStyle(SizeType.Absolute, 210)
            );

            root.ColumnStyles.Add(
                new ColumnStyle(SizeType.Percent, 100)
            );

            root.RowStyles.Add(
                new RowStyle(SizeType.Absolute, 48)
            );

            root.RowStyles.Add(
                new RowStyle(SizeType.Percent, 100)
            );

            root.RowStyles.Add(
                new RowStyle(SizeType.Absolute, 46)
            );

            // Thanh ket noi

            FlowLayoutPanel topBar = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                WrapContents = false,
                AutoScroll = true,
                Padding = new Padding(0, 6, 0, 0)
            };

            Label lblIp = new Label
            {
                Text = "IP:",
                AutoSize = true,
                Padding = new Padding(0, 5, 2, 0)
            };

            txtIp = new TextBox
            {
                Text = "127.0.0.1",
                Width = 110
            };

            txtPort = new TextBox
            {
                Text = "8882",
                Width = 55
            };

            txtUser = new TextBox
            {
                Text = "User_" + new Random().Next(100, 999),
                Width = 100
            };

            btnConnect = new Button
            {
                Text = "Join Chat",
                Width = 88,
                Height = 26
            };

            lblMyName = new Label
            {
                Text = "Chua vao phong",
                AutoSize = true,
                ForeColor = Color.DimGray,
                Padding = new Padding(5, 5, 0, 0)
            };

            btnConnect.Click += BtnConnect_Click;

            topBar.Controls.AddRange(new Control[]
            {
                lblIp,
                txtIp,
                txtPort,
                txtUser,
                btnConnect,
                lblMyName
            });

            root.SetColumnSpan(topBar, 2);
            root.Controls.Add(topBar, 0, 0);

            // Danh sach Client

            lstOnline = new ListBox
            {
                Dock = DockStyle.Fill,
                Font = new Font("Arial", 10)
            };

            // Khung chat

            rtbChat = new RichTextBox
            {
                Dock = DockStyle.Fill,
                ReadOnly = true,
                Font = new Font("Consolas", 9.5F),
                BackColor = Color.White
            };

            root.Controls.Add(lstOnline, 0, 1);
            root.Controls.Add(rtbChat, 1, 1);

            // Thanh gui tin nhan

            TableLayoutPanel bottomBar = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 5,
                RowCount = 1
            };

            bottomBar.ColumnStyles.Add(
                new ColumnStyle(SizeType.Percent, 100)
            );

            bottomBar.ColumnStyles.Add(
                new ColumnStyle(SizeType.Absolute, 86)
            );

            bottomBar.ColumnStyles.Add(
                new ColumnStyle(SizeType.Absolute, 86)
            );

            bottomBar.ColumnStyles.Add(
                new ColumnStyle(SizeType.Absolute, 96)
            );

            bottomBar.ColumnStyles.Add(
                new ColumnStyle(SizeType.Absolute, 86)
            );

            txtMsg = new TextBox
            {
                Dock = DockStyle.Fill,
                Margin = new Padding(0, 9, 6, 5)
            };

            btnSendRoom = new Button
            {
                Text = "Gui Phong",
                Dock = DockStyle.Fill
            };

            btnSendPm = new Button
            {
                Text = "Chat 1-1",
                Dock = DockStyle.Fill
            };

            btnSendServer = new Button
            {
                Text = "Chat Server",
                Dock = DockStyle.Fill
            };

            btnSendFile = new Button
            {
                Text = "Gui File",
                Dock = DockStyle.Fill
            };

            btnSendRoom.Click += BtnSendRoom_Click;
            btnSendPm.Click += BtnSendPm_Click;
            btnSendServer.Click += BtnSendServer_Click;
            btnSendFile.Click += BtnSendFile_Click;

            bottomBar.Controls.Add(txtMsg, 0, 0);
            bottomBar.Controls.Add(btnSendRoom, 1, 0);
            bottomBar.Controls.Add(btnSendPm, 2, 0);
            bottomBar.Controls.Add(btnSendServer, 3, 0);
            bottomBar.Controls.Add(btnSendFile, 4, 0);

            root.SetColumnSpan(bottomBar, 2);

            root.Controls.Add(bottomBar, 0, 2);

            Controls.Clear();
            Controls.Add(root);
        }

        // ==========================================
        // 2. KET NOI SERVER
        // ==========================================

        private void BtnConnect_Click(object sender, EventArgs e)
        {
            if (_connected)
            {
                Cleanup();
                SetState(false);

                lstOnline.Items.Clear();

                Log("Da roi phong chat.");

                return;
            }

            int port;

            if (!int.TryParse(txtPort.Text.Trim(), out port)
                || port < 1 || port > 65535)
            {
                MessageBox.Show("Port khong hop le!");
                return;
            }

            string ip = txtIp.Text.Trim();
            string user = txtUser.Text.Trim();

            if (string.IsNullOrWhiteSpace(ip))
            {
                MessageBox.Show("Vui long nhap IP Server!");
                return;
            }

            if (string.IsNullOrWhiteSpace(user)
                || user.Contains("|")
                || user.Contains(",")
                || user.Contains("\r")
                || user.Contains("\n"))
            {
                MessageBox.Show("Ten Client khong hop le!");
                return;
            }

            try
            {
                _client = new TcpClient();

                _client.Connect(ip, port);

                _stream = _client.GetStream();

                _connected = true;

                _assignedName = user;

                if (!SendText("JOIN|" + user))
                {
                    throw new IOException("Khong gui duoc JOIN.");
                }

                SetState(true);

                _thread = new Thread(ReceiveLoop);

                _thread.IsBackground = true;

                _thread.Start();

                Log("Da ket noi Chat Server.");

            }
            catch (Exception ex)
            {
                Cleanup();

                SetState(false);

                MessageBox.Show(
                    "Loi ket noi Server: " + ex.Message
                );
            }
        }

        // ==========================================
        // 3. CHAT NHOM
        // ==========================================

        private void BtnSendRoom_Click(object sender, EventArgs e)
        {
            if (!_connected) return;

            string message = CleanMessage(txtMsg.Text);

            if (string.IsNullOrWhiteSpace(message))
                return;

            if (SendText("MSG|" + message))
            {
                Log("[Phong] Ban: " + message);

                txtMsg.Clear();
            }
        }

        // ==========================================
        // 4. CHAT RIENG CLIENT - CLIENT
        // ==========================================

        private void BtnSendPm_Click(object sender, EventArgs e)
        {
            if (!_connected) return;

            string target = lstOnline.SelectedItem as string;

            if (string.IsNullOrEmpty(target)
                || target == _assignedName)
            {
                MessageBox.Show(
                    "Hay chon mot Client khac trong danh sach Online!"
                );

                return;
            }

            string message = CleanMessage(txtMsg.Text);

            if (string.IsNullOrWhiteSpace(message))
                return;

            string data = "PM|" + target + "|" + message;

            if (SendText(data))
            {
                Log("[Rieng toi " + target + "] Ban: " + message);

                txtMsg.Clear();
            }
        }

        // ==========================================
        // 5. CHAT CLIENT - SERVER
        // ==========================================

        private void BtnSendServer_Click(object sender, EventArgs e)
        {
            if (!_connected) return;

            string message = CleanMessage(txtMsg.Text);

            if (string.IsNullOrWhiteSpace(message))
                return;

            if (SendText("SERVER_CHAT|" + message))
            {
                Log("[Server] Ban: " + message);

                txtMsg.Clear();
            }
        }

        // ==========================================
        // 6. LAM SACH TIN NHAN
        // ==========================================

        private static string CleanMessage(string message)
        {
            return message
                .Replace("\r", " ")
                .Replace("\n", " ")
                .Trim();
        }

        // ==========================================
        // 7. GUI FILE CLIENT - CLIENT
        // ==========================================

        private void BtnSendFile_Click(object sender, EventArgs e)
        {
            if (!_connected) return;

            string target = lstOnline.SelectedItem as string;

            if (string.IsNullOrEmpty(target)
                || target == _assignedName)
            {
                MessageBox.Show(
                    "Hay chon Client nhan file!"
                );

                return;
            }

            using (OpenFileDialog ofd = new OpenFileDialog())
            {
                ofd.Title = "Chon file can gui";

                if (ofd.ShowDialog() != DialogResult.OK)
                    return;

                string filePath = ofd.FileName;

                Task.Run(delegate
                {
                    try
                    {
                        FileInfo info = new FileInfo(filePath);

                        if (info.Length > MAX_FILE_SIZE)
                        {
                            Log("File vuot qua gioi han 20 MB!");
                            return;
                        }

                        string fileName = Path.GetFileName(filePath);

                        if (fileName.Contains("|")
                            || fileName.Contains("\r")
                            || fileName.Contains("\n"))
                        {
                            Log("Ten file khong hop le!");
                            return;
                        }

                        using (FileStream fs = File.OpenRead(filePath))
                        {
                            long length = fs.Length;

                            if (length > MAX_FILE_SIZE)
                                throw new IOException("File qua 20 MB.");

                            lock (_sendLock)
                            {
                                if (!_connected || _stream == null)
                                    return;

                                string header =
                                    "FILE|" + target + "|" +
                                    fileName + "|" + length + "\n";

                                byte[] headerBytes =
                                    Encoding.UTF8.GetBytes(header);

                                _stream.Write(
                                    headerBytes,
                                    0,
                                    headerBytes.Length
                                );

                                byte[] buffer = new byte[BUFFER_SIZE];

                                int read;

                                while ((read = fs.Read(
                                    buffer, 0, buffer.Length)) > 0)
                                {
                                    if (!_connected)
                                        throw new IOException(
                                            "Ket noi da dong."
                                        );

                                    _stream.Write(buffer, 0, read);
                                }

                                _stream.Flush();
                            }
                        }

                        Log(
                            "Da gui file " + fileName +
                            " toi " + target
                        );
                    }
                    catch (Exception ex)
                    {
                        Log("Loi gui file: " + ex.Message);

                        Cleanup();

                        RunUi(delegate
                        {
                            SetState(false);
                        });
                    }
                });
            }
        }

        // ==========================================
        // 8. GUI DU LIEU TEXT
        // ==========================================

        private bool SendText(string message)
        {
            try
            {
                byte[] data = Encoding.UTF8.GetBytes(
                    message + "\n"
                );

                lock (_sendLock)
                {
                    if (!_connected || _stream == null)
                        return false;

                    _stream.Write(data, 0, data.Length);

                    _stream.Flush();
                }

                return true;
            }
            catch (Exception ex)
            {
                Log("Loi gui du lieu: " + ex.Message);

                Cleanup();

                RunUi(delegate
                {
                    SetState(false);
                });

                return false;
            }
        }

        // ==========================================
        // 9. NHAN DU LIEU TU SERVER
        // ==========================================

        private void ReceiveLoop()
        {
            NetworkStream stream = _stream;

            try
            {
                while (_connected && stream != null)
                {
                    string header = ReadLineUtf8(stream);

                    if (header == null)
                        break;

                    // Server cap ten Client

                    if (header.StartsWith("YOU|"))
                    {
                        string name = header.Substring(4).Trim();

                        _assignedName = name;

                        Log("Ten Client cua ban: " + name);

                        RunUi(delegate
                        {
                            lblMyName.Text = "Ban: " + name;
                        });
                    }

                    // Danh sach Client Online

                    else if (header.StartsWith("ONLINE|"))
                    {
                        string[] names = header.Substring(7).Split(
                            new char[] { ',' },
                            StringSplitOptions.RemoveEmptyEntries
                        );

                        RunUi(delegate
                        {
                            string previous =
                                lstOnline.SelectedItem as string;

                            lstOnline.BeginUpdate();

                            try
                            {
                                lstOnline.Items.Clear();

                                lstOnline.Items.AddRange(names);

                                if (previous != null
                                    && lstOnline.Items.Contains(previous))
                                {
                                    lstOnline.SelectedItem = previous;
                                }
                            }
                            finally
                            {
                                lstOnline.EndUpdate();
                            }
                        });
                    }

                    // Nhan file tu Client khac

                    else if (header.StartsWith("FILE_IN|"))
                    {
                        ReceiveFile(stream, header);
                    }

                    // Nhan tin nhan Server hoac Client

                    else
                    {
                        Log(header);
                    }
                }

                if (_connected)
                {
                    Log("Server da dong ket noi.");
                }
            }
            catch (Exception ex)
            {
                if (_connected)
                {
                    Log("Loi nhan du lieu: " + ex.Message);
                }
            }
            finally
            {
                Cleanup();

                RunUi(delegate
                {
                    SetState(false);

                    lstOnline.Items.Clear();
                });
            }
        }

        // ==========================================
        // 10. NHAN FILE
        // ==========================================

        private void ReceiveFile(
            NetworkStream stream,
            string header
        )
        {
            string[] parts = header.Split('|');

            if (parts.Length != 4)
                throw new IOException("Header file khong hop le.");

            string sender = parts[1];

            string fileName = Path.GetFileName(parts[2]);

            if (string.IsNullOrWhiteSpace(fileName))
                throw new IOException("Ten file khong hop le.");

            long length;

            if (!long.TryParse(parts[3], out length)
                || length < 0
                || length > MAX_FILE_SIZE)
            {
                throw new IOException(
                    "Kich thuoc file khong hop le."
                );
            }

            string outputPath = GetSafeFilePath(fileName);

            using (FileStream fs = File.Create(outputPath))
            {
                byte[] buffer = new byte[BUFFER_SIZE];

                long remaining = length;

                while (remaining > 0)
                {
                    int read = stream.Read(
                        buffer,
                        0,
                        (int)Math.Min(
                            buffer.Length,
                            remaining
                        )
                    );

                    if (read == 0)
                    {
                        throw new IOException(
                            "Ket noi bi ngat khi nhan file."
                        );
                    }

                    fs.Write(buffer, 0, read);

                    remaining -= read;
                }
            }

            Log(
                "Nhan file tu " + sender +
                ": " + fileName
            );

            Log("Duong dan: " + outputPath);

            RunUi(delegate
            {
                DialogResult result = MessageBox.Show(
                    "Da nhan file: " + fileName +
                    "\nBan co muon mo thu muc chua file?",
                    "Nhan file thanh cong",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Information
                );

                if (result == DialogResult.Yes)
                {
                    System.Diagnostics.Process.Start(
                        "explorer.exe",
                        "/select,\"" + outputPath + "\""
                    );
                }
            });
        }

        // ==========================================
        // 11. DOC HEADER TEXT
        // ==========================================

        private static string ReadLineUtf8(NetworkStream stream)
        {
            using (MemoryStream ms = new MemoryStream())
            {
                byte[] buffer = new byte[1];

                while (true)
                {
                    int count = stream.Read(buffer, 0, 1);

                    if (count == 0)
                    {
                        if (ms.Length == 0)
                            return null;

                        throw new IOException(
                            "Header bi ngat giua chung."
                        );
                    }

                    if (buffer[0] == '\n')
                        break;

                    if (buffer[0] != '\r')
                        ms.WriteByte(buffer[0]);

                    if (ms.Length > MAX_HEADER_SIZE)
                    {
                        throw new IOException(
                            "Header qua dai."
                        );
                    }
                }

                return Encoding.UTF8.GetString(ms.ToArray());
            }
        }

        // ==========================================
        // 12. TAO DUONG DAN LUU FILE AN TOAN
        // ==========================================

        private string GetSafeFilePath(string fileName)
        {
            string safeName = Path.GetFileName(fileName);

            string path = Path.Combine(
                _saveDir,
                safeName
            );

            if (!File.Exists(path))
                return path;

            string name = Path.GetFileNameWithoutExtension(
                safeName
            );

            string ext = Path.GetExtension(safeName);

            int i = 1;

            do
            {
                path = Path.Combine(
                    _saveDir,
                    name + "_" + i + ext
                );

                i++;
            }
            while (File.Exists(path));

            return path;
        }

        // ==========================================
        // 13. TRANG THAI GIAO DIEN
        // ==========================================

        private void SetState(bool on)
        {
            if (IsDisposed || Disposing)
                return;

            btnConnect.Text = on
                ? "Leave"
                : "Join Chat";

            btnSendRoom.Enabled = on;
            btnSendPm.Enabled = on;
            btnSendServer.Enabled = on;
            btnSendFile.Enabled = on;

            txtIp.Enabled = !on;
            txtPort.Enabled = !on;
            txtUser.Enabled = !on;

            if (!on)
            {
                _assignedName = "";

                lblMyName.Text = "Chua vao phong";
            }
        }

        // ==========================================
        // 14. HIEN THI TIN NHAN
        // ==========================================

        private void Log(string message)
        {
            RunUi(delegate
            {
                if (rtbChat == null || rtbChat.IsDisposed)
                    return;

                rtbChat.AppendText(
                    "[" +
                    DateTime.Now.ToString("HH:mm:ss") +
                    "] " +
                    message +
                    Environment.NewLine
                );

                rtbChat.ScrollToCaret();
            });
        }

        // ==========================================
        // 15. CAP NHAT GIAO DIEN AN TOAN
        // ==========================================

        private void RunUi(Action action)
        {
            if (IsDisposed || Disposing || !IsHandleCreated)
                return;

            try
            {
                if (InvokeRequired)
                {
                    BeginInvoke(action);
                }
                else
                {
                    action();
                }
            }
            catch (ObjectDisposedException)
            {
            }
            catch (InvalidOperationException)
            {
            }
        }

        // ==========================================
        // 16. DONG SOCKET
        // ==========================================

        public void Cleanup()
        {
            lock (_sendLock)
            {
                _connected = false;

                try
                {
                    _client?.Close();
                }
                catch
                {
                }

                try
                {
                    _stream?.Close();
                }
                catch
                {
                }

                _client = null;

                _stream = null;
            }
        }

        // ==========================================
        // 17. DISPOSE USERCONTROL
        // ==========================================

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                Cleanup();
            }

            base.Dispose(disposing);
        }
    }
}

