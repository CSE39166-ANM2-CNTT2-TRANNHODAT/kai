
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace LTM_TongHop_Server
{
    public partial class Form1 : Form
    {
        // ==========================================
        // 1. GIAO DIEN
        // ==========================================

        private RichTextBox rtbLog;
        private Button btnStart;
        private Button btnStop;
        private CheckBox chkAllowRestart;

        private ComboBox cboChatClients;
        private TextBox txtServerMessage;
        private Button btnSendServerMessage;

        private volatile bool _running = false;

        // ==========================================
        // 2. QUAN LY CLIENT CHAT
        // ==========================================

        private readonly object _chatLock = new object();

        private readonly Dictionary<string, ClientSession> _chatClients =
            new Dictionary<string, ClientSession>();

        private readonly List<TcpListener> _listeners =
            new List<TcpListener>();

        private const long MAX_FILE_SIZE = 20L * 1024 * 1024;
        private const int BUFFER_SIZE = 8192;
        private const int MAX_HEADER_SIZE = 8192;

        private class ClientSession
        {
            public string Name;
            public TcpClient Client;
            public NetworkStream Stream;

            public readonly object WriteLock = new object();
        }

        // ==========================================
        // 3. LAB 3 - DIEU KHIEN AM LUONG
        // ==========================================

        private const byte VK_VOLUME_MUTE = 0xAD;
        private const byte VK_VOLUME_DOWN = 0xAE;
        private const byte VK_VOLUME_UP = 0xAF;

        private const uint KEYEVENTF_EXTENDEDKEY = 0x0001;
        private const uint KEYEVENTF_KEYUP = 0x0002;

        [DllImport("user32.dll")]
        private static extern void keybd_event(
            byte bVk,
            byte bScan,
            uint dwFlags,
            UIntPtr dwExtraInfo
        );

        // ==========================================
        // 4. KHOI TAO FORM
        // ==========================================

        public Form1()
        {
            InitializeComponent();

            Text = "LTM TONG HOP SERVER";
            Width = 850;
            Height = 630;
            StartPosition = FormStartPosition.CenterScreen;

            BuildServerUI();

            FormClosing += Form1_FormClosing;
        }

        // ==========================================
        // 5. TAO GIAO DIEN
        // ==========================================

        private void BuildServerUI()
        {
            btnStart = new Button
            {
                Text = "Start All Servers",
                Location = new Point(12, 12),
                Size = new Size(145, 34)
            };

            btnStop = new Button
            {
                Text = "Stop All Servers",
                Location = new Point(165, 12),
                Size = new Size(145, 34),
                Enabled = false
            };

            chkAllowRestart = new CheckBox
            {
                Text = "Cho phep Restart that",
                Location = new Point(330, 20),
                AutoSize = true
            };

            rtbLog = new RichTextBox
            {
                Location = new Point(12, 58),
                Size = new Size(810, 455),
                Anchor = AnchorStyles.Top |
                         AnchorStyles.Bottom |
                         AnchorStyles.Left |
                         AnchorStyles.Right,
                ReadOnly = true,
                Font = new Font("Consolas", 9.5F)
            };

            Label lblChat = new Label
            {
                Text = "Chat voi Client:",
                Location = new Point(12, 535),
                AutoSize = true
            };

            cboChatClients = new ComboBox
            {
                Location = new Point(115, 531),
                Width = 150,
                DropDownStyle = ComboBoxStyle.DropDownList
            };

            txtServerMessage = new TextBox
            {
                Location = new Point(275, 531),
                Width = 400,
                Anchor = AnchorStyles.Left |
                         AnchorStyles.Right |
                         AnchorStyles.Bottom
            };

            btnSendServerMessage = new Button
            {
                Text = "Gui tin nhan",
                Location = new Point(685, 529),
                Width = 120,
                Anchor = AnchorStyles.Right |
                         AnchorStyles.Bottom
            };

            btnStart.Click += BtnStart_Click;
            btnStop.Click += BtnStop_Click;
            btnSendServerMessage.Click += BtnSendServerMessage_Click;

            Controls.Add(btnStart);
            Controls.Add(btnStop);
            Controls.Add(chkAllowRestart);
            Controls.Add(rtbLog);
            Controls.Add(lblChat);
            Controls.Add(cboChatClients);
            Controls.Add(txtServerMessage);
            Controls.Add(btnSendServerMessage);

            cboChatClients.Items.Add("ALL");
            cboChatClients.SelectedIndex = 0;
        }

        // ==========================================
        // 6. START SERVER
        // ==========================================

        private void BtnStart_Click(object sender, EventArgs e)
        {
            StartServers();
        }

        private void StartServers()
        {
            if (_running)
                return;

            try
            {
                _running = true;

                StartListener(1308, HandleLab1);
                StartListener(8882, HandleLab2);
                StartListener(8888, HandleLab3);

                btnStart.Enabled = false;
                btnStop.Enabled = true;

                Log("====================================");
                Log("DA KHOI DONG TAT CA SERVER");
                Log("LAB 1 - CALCULATOR: PORT 1308");
                Log("LAB 2 - CHAT: PORT 8882");
                Log("LAB 3 - SYSTEM CONTROL: PORT 8888");
                Log("====================================");
            }
            catch (Exception ex)
            {
                _running = false;
                StopListeners();

                btnStart.Enabled = true;
                btnStop.Enabled = false;

                Log("Loi khoi dong Server: " + ex.Message);
            }
        }

        // ==========================================
        // 7. TAO TCP LISTENER
        // ==========================================

        private void StartListener(
            int port,
            Action<TcpClient> handler)
        {
            TcpListener listener = new TcpListener(
                IPAddress.Any,
                port
            );

            listener.Start();

            lock (_listeners)
            {
                _listeners.Add(listener);
            }

            Thread thread = new Thread(delegate ()
            {
                AcceptLoop(listener, port, handler);
            });

            thread.IsBackground = true;
            thread.Start();

            Log("Dang lang nghe cong " + port);
        }

        // ==========================================
        // 8. CHAP NHAN CLIENT
        // ==========================================

        private void AcceptLoop(
            TcpListener listener,
            int port,
            Action<TcpClient> handler)
        {
            while (_running)
            {
                try
                {
                    TcpClient client = listener.AcceptTcpClient();
                    client.NoDelay = true;

                    Log("[Port " + port + "] Co Client ket noi.");

                    Thread thread = new Thread(delegate ()
                    {
                        handler(client);
                    });

                    thread.IsBackground = true;
                    thread.Start();
                }
                catch (SocketException)
                {
                    if (_running)
                        Log("Loi Socket tai cong " + port);

                    break;
                }
                catch (ObjectDisposedException)
                {
                    break;
                }
                catch (Exception ex)
                {
                    if (_running)
                        Log("Loi Accept: " + ex.Message);
                }
            }
        }

        // ==========================================
        // 9. DUNG LISTENER
        // ==========================================

        private void StopListeners()
        {
            lock (_listeners)
            {
                foreach (TcpListener listener in _listeners)
                {
                    try
                    {
                        listener.Stop();
                    }
                    catch
                    {
                    }
                }

                _listeners.Clear();
            }
        }

        // ==========================================
        // 10. STOP SERVER
        // ==========================================

        private void BtnStop_Click(object sender, EventArgs e)
        {
            StopServers();
        }

        private void StopServers()
        {
            _running = false;

            StopListeners();

            List<ClientSession> clients;

            lock (_chatLock)
            {
                clients = new List<ClientSession>(
                    _chatClients.Values
                );

                _chatClients.Clear();
            }

            foreach (ClientSession c in clients)
            {
                try
                {
                    c.Client.Close();
                }
                catch
                {
                }
            }

            if (btnStart != null)
                btnStart.Enabled = true;

            if (btnStop != null)
                btnStop.Enabled = false;

            if (cboChatClients != null)
            {
                cboChatClients.Items.Clear();
                cboChatClients.Items.Add("ALL");
                cboChatClients.SelectedIndex = 0;
            }

            Log("Da dung tat ca Server.");
        }

        // ==========================================
        // 11. DONG FORM
        // ==========================================

        private void Form1_FormClosing(
            object sender,
            FormClosingEventArgs e)
        {
            StopServers();
        }

        // ==========================================
        // LAB 1 - CALCULATOR
        // ==========================================

        private void HandleLab1(TcpClient client)
        {
            using (client)
            using (NetworkStream ns = client.GetStream())
            using (StreamReader sr = new StreamReader(ns, Encoding.UTF8))
            using (StreamWriter sw = new StreamWriter(
                ns,
                new UTF8Encoding(false)
            )
            {
                AutoFlush = true
            })
            {
                try
                {
                    string line;

                    while (_running &&
                        (line = sr.ReadLine()) != null)
                    {
                        string[] p = line.Split('|');
                        string reply = "INVALID";

                        double a;
                        double b;

                        if (p.Length == 4 &&
                            p[0] == "CALC" &&
                            double.TryParse(p[1], out a) &&
                            double.TryParse(p[3], out b))
                        {
                            if (p[2] == "+")
                                reply = "Ket qua: " + (a + b);

                            else if (p[2] == "-")
                                reply = "Ket qua: " + (a - b);

                            else if (p[2] == "*")
                                reply = "Ket qua: " + (a * b);

                            else if (p[2] == "/")
                            {
                                reply = b == 0
                                    ? "Loi chia cho 0"
                                    : "Ket qua: " + (a / b);
                            }
                        }
                        else if (p.Length == 2 &&
                            p[0] == "CHECK")
                        {
                            long n;

                            if (long.TryParse(p[1], out n))
                            {
                                string chanLe =
                                    n % 2 == 0 ? "Chan" : "Le";

                                string nguyenTo =
                                    IsPrime(n)
                                    ? "So nguyen to"
                                    : "Khong phai so nguyen to";

                                reply = n + ": " +
                                    chanLe + ", " + nguyenTo;
                            }
                        }

                        sw.WriteLine(reply);

                        Log("[Lab 1] " + line + " -> " + reply);
                    }
                }
                catch (Exception ex)
                {
                    Log("[Lab 1] " + ex.Message);
                }
            }
        }

        private static bool IsPrime(long n)
        {
            if (n < 2)
                return false;

            for (long i = 2; i <= n / i; i++)
            {
                if (n % i == 0)
                    return false;
            }

            return true;
        }

        // ==========================================
        // LAB 2 - CHAT SERVER
        // ==========================================

        private void HandleLab2(TcpClient client)
        {
            ClientSession session = new ClientSession();

            session.Client = client;
            session.Stream = client.GetStream();

            try
            {
                // NHAN LENH JOIN

                string join = ReadLineUtf8(session.Stream);

                if (join == null || !join.StartsWith("JOIN|"))
                {
                    SendLine(session, "ERROR|JOIN khong hop le");
                    return;
                }

                string baseName = join.Substring(5).Trim();

                if (string.IsNullOrWhiteSpace(baseName) ||
                    baseName.Contains("|") ||
                    baseName.Contains(",") ||
                    baseName.Contains("\r") ||
                    baseName.Contains("\n"))
                {
                    SendLine(session, "ERROR|Ten Client khong hop le");
                    return;
                }

                // TAO TEN CLIENT DUY NHAT

                lock (_chatLock)
                {
                    string uniqueName = baseName;
                    int suffix = 1;

                    while (_chatClients.ContainsKey(uniqueName))
                    {
                        uniqueName = baseName + "_" + suffix;
                        suffix++;
                    }

                    session.Name = uniqueName;
                    _chatClients.Add(session.Name, session);
                }

                Log("[Lab 2] " + session.Name + " da ket noi.");

                // GUI TEN DUOC CAP

                SendLine(session, "YOU|" + session.Name);

                // CAP NHAT DANH SACH ONLINE

                BroadcastOnline();
                UpdateChatClientList();

                BroadcastTextExcept(
                    "[Server]: " + session.Name + " da vao phong.",
                    session
                );

                // NHAN DU LIEU TU CLIENT

                while (_running)
                {
                    string header = ReadLineUtf8(session.Stream);

                    if (header == null)
                        break;

                    // CHAT NHOM

                    if (header.StartsWith("MSG|"))
                    {
                        string message = header.Substring(4);

                        if (string.IsNullOrWhiteSpace(message))
                            continue;

                        Log("[Chat] " + session.Name + ": " + message);

                        BroadcastTextExcept(
                            session.Name + ": " + message,
                            session
                        );
                    }

                    // CHAT RIENG

                    else if (header.StartsWith("PM|"))
                    {
                        string[] p = header.Split(
                            new char[] { '|' },
                            3
                        );

                        if (p.Length != 3)
                        {
                            SendLine(session, "[Server]: Lenh PM khong hop le.");
                            continue;
                        }

                        string targetName = p[1];
                        string message = p[2];

                        ClientSession receiver = null;

                        lock (_chatLock)
                        {
                            _chatClients.TryGetValue(
                                targetName,
                                out receiver
                            );
                        }

                        if (receiver == null || receiver == session)
                        {
                            SendLine(
                                session,
                                "[Server]: Khong tim thay nguoi nhan."
                            );

                            continue;
                        }

                        SendLine(
                            receiver,
                            "[Rieng tu " + session.Name + "]: " + message
                        );

                        Log(
                            "[PM] " + session.Name +
                            " -> " + targetName + ": " + message
                        );
                    }

                    // CLIENT CHAT VOI SERVER

                    else if (header.StartsWith("SERVER_CHAT|"))
                    {
                        string message = header.Substring(
                            "SERVER_CHAT|".Length
                        );

                        Log(
                            "[Client -> Server] " +
                            session.Name + ": " + message
                        );

                        SendLine(
                            session,
                            "[Server phan hoi]: Server da nhan tin nhan cua ban: " +
                            message
                        );
                    }

                    // CLIENT GUI FILE

                    else if (header.StartsWith("FILE|"))
                    {
                        HandleFile(session, header);
                    }

                    else
                    {
                        SendLine(session, "[Server]: Lenh khong hop le.");
                    }
                }
            }
            catch (Exception ex)
            {
                if (_running)
                {
                    Log(
                        "[Lab 2] Loi Client " +
                        session.Name + ": " + ex.Message
                    );
                }
            }
            finally
            {
                RemoveClient(session);

                try
                {
                    client.Close();
                }
                catch
                {
                }
            }
        }

        // ==========================================
        // 12. SERVER GUI TIN NHAN CHO CLIENT
        // ==========================================

        private void BtnSendServerMessage_Click(
            object sender,
            EventArgs e)
        {
            string message = txtServerMessage.Text.Trim();

            if (string.IsNullOrWhiteSpace(message))
            {
                MessageBox.Show("Vui long nhap tin nhan!");
                return;
            }

            if (!_running)
            {
                MessageBox.Show("Server chua duoc khoi dong!");
                return;
            }

            if (cboChatClients.SelectedItem == null)
            {
                MessageBox.Show("Chua co Client nao ket noi!");
                return;
            }

            string target = cboChatClients.SelectedItem.ToString();

            if (target == "ALL")
            {
                BroadcastText("[Server]: " + message);

                Log("[Server -> ALL]: " + message);
            }
            else
            {
                ClientSession receiver = null;

                lock (_chatLock)
                {
                    _chatClients.TryGetValue(
                        target,
                        out receiver
                    );
                }

                if (receiver == null)
                {
                    MessageBox.Show("Client khong con ket noi!");

                    UpdateChatClientList();
                    return;
                }

                try
                {
                    SendLine(
                        receiver,
                        "[Server]: " + message
                    );

                    Log("[Server -> " + target + "]: " + message);
                }
                catch (Exception ex)
                {
                    MessageBox.Show(
                        "Khong gui duoc tin nhan: " + ex.Message
                    );
                }
            }

            txtServerMessage.Clear();
        }

        // ==========================================
        // 13. CAP NHAT COMBOBOX CLIENT ONLINE
        // ==========================================

        private void UpdateChatClientList()
        {
            if (IsDisposed || !IsHandleCreated)
                return;

            try
            {
                BeginInvoke(new Action(delegate
                {
                    if (cboChatClients == null ||
                        cboChatClients.IsDisposed)
                        return;

                    string selected = "ALL";

                    if (cboChatClients.SelectedItem != null)
                    {
                        selected = cboChatClients.SelectedItem.ToString();
                    }

                    List<string> names = new List<string>();

                    lock (_chatLock)
                    {
                        foreach (string name in _chatClients.Keys)
                        {
                            names.Add(name);
                        }
                    }

                    cboChatClients.Items.Clear();
                    cboChatClients.Items.Add("ALL");

                    foreach (string name in names)
                    {
                        cboChatClients.Items.Add(name);
                    }

                    if (cboChatClients.Items.Contains(selected))
                        cboChatClients.SelectedItem = selected;
                    else
                        cboChatClients.SelectedIndex = 0;
                }));
            }
            catch
            {
            }
        }

        // ==========================================
        // 14. TRUYEN FILE GIUA HAI CLIENT
        // ==========================================

        private void HandleFile(
            ClientSession sender,
            string header)
        {
            string[] p = header.Split('|');

            if (p.Length != 4)
                throw new IOException("Header file khong hop le.");

            string targetName = p[1];
            string fileName = Path.GetFileName(p[2]);

            long length;

            if (string.IsNullOrWhiteSpace(fileName) ||
                p[2].Contains("\r") ||
                p[2].Contains("\n") ||
                !long.TryParse(p[3], out length) ||
                length < 0 ||
                length > MAX_FILE_SIZE)
            {
                throw new IOException("Thong tin file khong hop le.");
            }

            ClientSession receiver = null;

            lock (_chatLock)
            {
                _chatClients.TryGetValue(
                    targetName,
                    out receiver
                );
            }

            if (receiver == null || receiver == sender)
            {
                DiscardBytes(sender.Stream, length);

                SendLine(
                    sender,
                    "[Server]: Khong tim thay nguoi nhan file."
                );

                return;
            }

            try
            {
                lock (receiver.WriteLock)
                {
                    string fileHeader =
                        "FILE_IN|" +
                        sender.Name + "|" +
                        fileName + "|" +
                        length + "\n";

                    byte[] headerBytes =
                        Encoding.UTF8.GetBytes(fileHeader);

                    receiver.Stream.Write(
                        headerBytes,
                        0,
                        headerBytes.Length
                    );

                    CopyExact(
                        sender.Stream,
                        receiver.Stream,
                        length
                    );

                    receiver.Stream.Flush();
                }

                Log(
                    "[File] " + sender.Name +
                    " -> " + targetName +
                    ": " + fileName +
                    " (" + length + " bytes)"
                );

                SendLine(
                    sender,
                    "[Server]: Da chuyen file " +
                    fileName + " toi " + targetName
                );
            }
            catch (Exception ex)
            {
                SendLine(
                    sender,
                    "[Server]: Loi chuyen file: " + ex.Message
                );

                throw;
            }
        }

        // ==========================================
        // 15. GUI DU LIEU CHO MOT CLIENT
        // ==========================================

        private static void SendLine(
            ClientSession session,
            string message)
        {
            lock (session.WriteLock)
            {
                if (session.Stream == null)
                    throw new IOException("Stream da dong.");

                byte[] data = Encoding.UTF8.GetBytes(
                    message + "\n"
                );

                session.Stream.Write(
                    data,
                    0,
                    data.Length
                );

                session.Stream.Flush();
            }
        }

        // ==========================================
        // 16. CAP NHAT ONLINE CHO CLIENT
        // ==========================================

        private void BroadcastOnline()
        {
            List<ClientSession> snapshot;
            string message;

            lock (_chatLock)
            {
                message = "ONLINE|" +
                    string.Join(",", _chatClients.Keys);

                snapshot = new List<ClientSession>(
                    _chatClients.Values
                );
            }

            foreach (ClientSession c in snapshot)
            {
                try
                {
                    SendLine(c, message);
                }
                catch (Exception ex)
                {
                    Log(
                        "[Lab 2] Loi cap nhat Online cho " +
                        c.Name + ": " + ex.Message
                    );
                }
            }
        }

        // ==========================================
        // 17. GUI TIN NHAN DEN TAT CA CLIENT
        // ==========================================

        private void BroadcastText(string message)
        {
            List<ClientSession> snapshot;

            lock (_chatLock)
            {
                snapshot = new List<ClientSession>(
                    _chatClients.Values
                );
            }

            foreach (ClientSession c in snapshot)
            {
                try
                {
                    SendLine(c, message);
                }
                catch (Exception ex)
                {
                    Log(
                        "[Lab 2] Loi gui toi " +
                        c.Name + ": " + ex.Message
                    );
                }
            }
        }

        // ==========================================
        // 18. GUI TIN NHAN NGOAI TRU NGUOI GUI
        // ==========================================

        private void BroadcastTextExcept(
            string message,
            ClientSession excluded)
        {
            List<ClientSession> snapshot;

            lock (_chatLock)
            {
                snapshot = new List<ClientSession>(
                    _chatClients.Values
                );
            }

            foreach (ClientSession c in snapshot)
            {
                if (c == excluded)
                    continue;

                try
                {
                    SendLine(c, message);
                }
                catch (Exception ex)
                {
                    Log(
                        "[Lab 2] Loi gui toi " +
                        c.Name + ": " + ex.Message
                    );
                }
            }
        }

        // ==========================================
        // 19. XOA CLIENT KHI NGAT KET NOI
        // ==========================================

        private void RemoveClient(ClientSession session)
        {
            if (string.IsNullOrEmpty(session.Name))
                return;

            bool removed = false;

            lock (_chatLock)
            {
                ClientSession current;

                if (_chatClients.TryGetValue(
                    session.Name,
                    out current) &&
                    current == session)
                {
                    _chatClients.Remove(session.Name);
                    removed = true;
                }
            }

            if (removed)
            {
                Log("[Lab 2] " + session.Name + " da roi phong.");

                BroadcastOnline();
                UpdateChatClientList();

                BroadcastText(
                    "[Server]: " + session.Name + " da roi phong."
                );
            }
        }

        // ==========================================
        // 20. DOC HEADER UTF8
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
                        throw new IOException("Header qua dai.");
                    }
                }

                return Encoding.UTF8.GetString(ms.ToArray());
            }
        }

        // ==========================================
        // 21. COPY CHINH XAC SO BYTE
        // ==========================================

        private static void CopyExact(
            Stream source,
            Stream destination,
            long length)
        {
            byte[] buffer = new byte[BUFFER_SIZE];
            long remaining = length;

            while (remaining > 0)
            {
                int need = (int)Math.Min(
                    buffer.Length,
                    remaining
                );

                int read = source.Read(buffer, 0, need);

                if (read == 0)
                {
                    throw new IOException(
                        "Client gui file bi ngat ket noi."
                    );
                }

                destination.Write(buffer, 0, read);

                remaining -= read;
            }
        }

        // ==========================================
        // 22. BO QUA SO BYTE FILE
        // ==========================================

        private static void DiscardBytes(
            Stream source,
            long length)
        {
            byte[] buffer = new byte[BUFFER_SIZE];
            long remaining = length;

            while (remaining > 0)
            {
                int need = (int)Math.Min(
                    buffer.Length,
                    remaining
                );

                int read = source.Read(buffer, 0, need);

                if (read == 0)
                {
                    throw new IOException(
                        "Client ngat ket noi khi gui file."
                    );
                }

                remaining -= read;
            }
        }

        // ==========================================
        // LAB 3 - SYSTEM CONTROL
        // ==========================================

        private void HandleLab3(TcpClient client)
        {
            using (client)
            using (NetworkStream ns = client.GetStream())
            using (StreamReader sr = new StreamReader(ns, Encoding.UTF8))
            using (StreamWriter sw = new StreamWriter(
                ns,
                new UTF8Encoding(false)
            )
            {
                AutoFlush = true
            })
            {
                try
                {
                    string cmd;

                    while (_running &&
                        (cmd = sr.ReadLine()) != null)
                    {
                        Log("[Lab 3] Lenh: " + cmd);

                        if (cmd == "MUTE")
                        {
                            PressVolumeKey(VK_VOLUME_MUTE);
                            sw.WriteLine("OK: MUTE");
                        }
                        else if (cmd == "VOL_UP")
                        {
                            PressVolumeKey(VK_VOLUME_UP);
                            sw.WriteLine("OK: VOL_UP");
                        }
                        else if (cmd == "VOL_DOWN")
                        {
                            PressVolumeKey(VK_VOLUME_DOWN);
                            sw.WriteLine("OK: VOL_DOWN");
                        }
                        else if (cmd == "RESTART")
                        {
                            bool allow = false;

                            try
                            {
                                if (IsHandleCreated && !IsDisposed)
                                {
                                    Invoke(new Action(delegate
                                    {
                                        allow = chkAllowRestart.Checked;
                                    }));
                                }
                            }
                            catch
                            {
                                allow = false;
                            }

                            if (allow)
                            {
                                Process.Start(
                                    new ProcessStartInfo
                                    {
                                        FileName = "shutdown",
                                        Arguments = "/r /t 5",
                                        CreateNoWindow = true,
                                        UseShellExecute = false
                                    }
                                );

                                sw.WriteLine(
                                    "OK: Restarting in 5 seconds"
                                );
                            }
                            else
                            {
                                sw.WriteLine(
                                    "BLOCKED: Restart chua duoc cho phep."
                                );
                            }
                        }
                        else
                        {
                            sw.WriteLine("UNKNOWN_CMD: " + cmd);
                        }
                    }
                }
                catch (Exception ex)
                {
                    Log("[Lab 3] Loi: " + ex.Message);
                }
            }
        }

        // ==========================================
        // 23. DIEU KHIEN AM LUONG
        // ==========================================

        private static void PressVolumeKey(byte vk)
        {
            keybd_event(
                vk,
                0,
                KEYEVENTF_EXTENDEDKEY,
                UIntPtr.Zero
            );

            keybd_event(
                vk,
                0,
                KEYEVENTF_EXTENDEDKEY | KEYEVENTF_KEYUP,
                UIntPtr.Zero
            );
        }

        // ==========================================
        // 24. GHI LOG
        // ==========================================

        private void Log(string message)
        {
            if (IsDisposed || !IsHandleCreated)
                return;

            try
            {
                if (InvokeRequired)
                {
                    BeginInvoke(
                        new Action<string>(Log),
                        message
                    );

                    return;
                }

                if (rtbLog == null || rtbLog.IsDisposed)
                    return;

                rtbLog.AppendText(
                    "[" +
                    DateTime.Now.ToString("HH:mm:ss") +
                    "] " +
                    message +
                    Environment.NewLine
                );

                rtbLog.ScrollToCaret();
            }
            catch
            {
            }
        }
    }
}
