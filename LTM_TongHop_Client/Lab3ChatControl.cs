
using System;
using System.Drawing;
using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using System.ComponentModel;

using AxMSTSCLib;
using MSTSCLib;

namespace LTM_TongHop_Client
{
    public class Lab3RemoteControl : UserControl
    {
        // =====================================
        // 1. KHAI BAO BIEN
        // =====================================

        // TCP SOCKET
        private TextBox txtIp, txtPort;
        private Button btnConnectSocket, btnDisconnectSocket;
        private Label lblSocketStatus;

        // SYSTEM CONTROL
        private Button btnRestart, btnMute;
        private Button btnVolUp, btnVolDown;

        // REMOTE DESKTOP
        private TextBox txtRdpUser;
        private Button btnConnectRdp, btnDisconnectRdp;
        private Label lblRdpStatus;
        private AxMsRdpClient7NotSafeForScripting rdpClient;

        // KEYBOARD TEST
        private TextBox txtInputTest, txtKeyboardTest;
        private Button btnStartKeylog, btnStopKeylog;
        private bool isKeylogRunning = false;

        // LOG
        private RichTextBox rtbLog;

        // SOCKET
        private TcpClient tcpClient;
        private NetworkStream stream;
        private StreamReader reader;
        private StreamWriter writer;
        private Thread receiveThread;

        private readonly object ioLock = new object();

        private volatile bool isSocketConnected = false;
        private volatile bool isClosing = false;

        // =====================================
        // 2. CONSTRUCTOR
        // =====================================

        public Lab3RemoteControl()
        {
            InitializeUI();
        }

        // =====================================
        // 3. TAO CONTROL
        // =====================================

        private Label CreateLabel(
            string text, int x, int y,
            int width, int height,
            int fontSize = 9, bool bold = false)
        {
            Label lbl = new Label();

            lbl.Text = text;
            lbl.SetBounds(x, y, width, height);

            lbl.Font = new Font(
                "Arial",
                fontSize,
                bold ? FontStyle.Bold : FontStyle.Regular
            );

            return lbl;
        }

        private TextBox CreateTextBox(
            string text, int x, int y,
            int width, int height)
        {
            TextBox txt = new TextBox();

            txt.Text = text;
            txt.SetBounds(x, y, width, height);

            return txt;
        }

        private Button CreateButton(
            string text, int x, int y,
            int width, int height)
        {
            Button btn = new Button();

            btn.Text = text;
            btn.SetBounds(x, y, width, height);

            return btn;
        }

        // =====================================
        // 4. TAO GIAO DIEN
        // =====================================

        private void InitializeUI()
        {
            SuspendLayout();

            Dock = DockStyle.Fill;
            BackColor = Color.White;

            // LEFT PANEL

            Panel leftPanel = new Panel();

            leftPanel.Dock = DockStyle.Left;
            leftPanel.Width = 300;
            leftPanel.BackColor = Color.FromArgb(245, 245, 245);
            leftPanel.AutoScroll = true;

            // RIGHT PANEL

            Panel rightPanel = new Panel();

            rightPanel.Dock = DockStyle.Fill;
            rightPanel.BackColor = Color.White;

            // =================================
            // TCP CONNECTION
            // =================================

            Label lblTitle = CreateLabel(
                "TARGET CONNECTION",
                15, 15, 260, 30, 12, true
            );

            Label lblIp = CreateLabel(
                "IP Address:",
                15, 55, 100, 25
            );

            txtIp = CreateTextBox(
                "127.0.0.1",
                15, 80, 255, 25
            );

            Label lblPort = CreateLabel(
                "TCP Port:",
                15, 115, 100, 25
            );

            txtPort = CreateTextBox(
                "8888",
                15, 140, 255, 25
            );

            btnConnectSocket = CreateButton(
                "Connect Socket",
                15, 180, 120, 35
            );

            btnDisconnectSocket = CreateButton(
                "Disconnect",
                145, 180, 125, 35
            );

            btnDisconnectSocket.Enabled = false;

            lblSocketStatus = CreateLabel(
                "Socket: Disconnected",
                15, 220, 260, 25
            );

            lblSocketStatus.ForeColor = Color.Red;

            btnConnectSocket.Click += BtnConnectSocket_Click;
            btnDisconnectSocket.Click += BtnDisconnectSocket_Click;

            // =================================
            // SYSTEM CONTROL
            // =================================

            Label lblSystem = CreateLabel(
                "SYSTEM CONTROLS",
                15, 260, 260, 25, 11, true
            );

            btnRestart = CreateButton(
                "Restart",
                15, 295, 120, 35
            );

            btnMute = CreateButton(
                "Mute",
                145, 295, 125, 35
            );

            btnVolUp = CreateButton(
                "Volume Up",
                15, 340, 120, 35
            );

            btnVolDown = CreateButton(
                "Volume Down",
                145, 340, 125, 35
            );

            btnRestart.Click += delegate
            {
                DialogResult result = MessageBox.Show(
                    "Ban co chac chan muon khoi dong lai may Server?",
                    "Xac nhan Restart",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Warning
                );

                if (result == DialogResult.Yes)
                    SendCommand("RESTART");
            };

            btnMute.Click += delegate
            {
                SendCommand("MUTE");
            };

            btnVolUp.Click += delegate
            {
                SendCommand("VOL_UP");
            };

            btnVolDown.Click += delegate
            {
                SendCommand("VOL_DOWN");
            };

            // =================================
            // REMOTE DESKTOP
            // =================================

            Label lblRdp = CreateLabel(
                "REMOTE DESKTOP",
                15, 390, 260, 25, 11, true
            );

            Label lblUsername = CreateLabel(
                "Username:",
                15, 425, 100, 25
            );

            txtRdpUser = CreateTextBox(
                "",
                15, 450, 255, 25
            );

            btnConnectRdp = CreateButton(
                "Connect RDP",
                15, 490, 120, 35
            );

            btnDisconnectRdp = CreateButton(
                "Disconnect RDP",
                145, 490, 125, 35
            );

            btnDisconnectRdp.Enabled = false;

            lblRdpStatus = CreateLabel(
                "RDP: Disconnected",
                15, 530, 260, 25
            );

            lblRdpStatus.ForeColor = Color.Red;

            btnConnectRdp.Click += BtnConnectRdp_Click;
            btnDisconnectRdp.Click += BtnDisconnectRdp_Click;

            // =================================
            // KEYBOARD TEST
            // =================================

            Label lblKeyboard = CreateLabel(
                "KEYBOARD TEST",
                15, 570, 260, 25, 11, true
            );

            Label lblInput = CreateLabel(
                "Nhap noi dung kiem tra:",
                15, 600, 260, 25
            );

            txtInputTest = CreateTextBox(
                "",
                15, 625, 255, 25
            );

            txtInputTest.Enabled = false;

            txtInputTest.KeyPress += TxtInputTest_KeyPress;
            txtInputTest.KeyDown += TxtInputTest_KeyDown;

            btnStartKeylog = CreateButton(
                "Start Test",
                15, 660, 120, 35
            );

            btnStopKeylog = CreateButton(
                "Stop Test",
                145, 660, 125, 35
            );

            btnStopKeylog.Enabled = false;

            btnStartKeylog.Click += BtnStartKeylog_Click;
            btnStopKeylog.Click += BtnStopKeylog_Click;

            Label lblResult = CreateLabel(
                "Keyboard Test Result:",
                15, 705, 260, 25
            );

            txtKeyboardTest = CreateTextBox(
                "",
                15, 730, 255, 100
            );

            txtKeyboardTest.Multiline = true;
            txtKeyboardTest.ReadOnly = true;
            txtKeyboardTest.ScrollBars = ScrollBars.Vertical;

            // =================================
            // ADD LEFT PANEL
            // =================================

            leftPanel.Controls.AddRange(new Control[]
            {
                lblTitle,
                lblIp, txtIp,
                lblPort, txtPort,
                btnConnectSocket,
                btnDisconnectSocket,
                lblSocketStatus,

                lblSystem,
                btnRestart,
                btnMute,
                btnVolUp,
                btnVolDown,

                lblRdp,
                lblUsername,
                txtRdpUser,
                btnConnectRdp,
                btnDisconnectRdp,
                lblRdpStatus,

                lblKeyboard,
                lblInput,
                txtInputTest,
                btnStartKeylog,
                btnStopKeylog,
                lblResult,
                txtKeyboardTest
            });

            // =================================
            // RDP HEADER
            // =================================

            Panel rdpHeader = new Panel();

            rdpHeader.Dock = DockStyle.Top;
            rdpHeader.Height = 35;
            rdpHeader.BackColor = Color.FromArgb(230, 230, 230);

            Label lblScreen = CreateLabel(
                "REMOTE DESKTOP SCREEN",
                0, 0, 400, 35, 10, true
            );

            lblScreen.Dock = DockStyle.Fill;
            lblScreen.TextAlign = ContentAlignment.MiddleCenter;

            rdpHeader.Controls.Add(lblScreen);

            // =================================
            // RDP CONTROL
            // =================================

            rdpClient = new AxMsRdpClient7NotSafeForScripting();

            ((ISupportInitialize)rdpClient).BeginInit();

            rdpClient.Name = "rdpClient";
            rdpClient.Dock = DockStyle.Fill;
            rdpClient.Enabled = true;

            rdpClient.OnConnected += RdpClient_OnConnected;
            rdpClient.OnDisconnected += RdpClient_OnDisconnected;

            ((ISupportInitialize)rdpClient).EndInit();

            // =================================
            // LOG
            // =================================

            rtbLog = new RichTextBox();

            rtbLog.Dock = DockStyle.Bottom;
            rtbLog.Height = 150;
            rtbLog.ReadOnly = true;

            rtbLog.BackColor = Color.FromArgb(30, 30, 30);
            rtbLog.ForeColor = Color.White;
            rtbLog.Font = new Font("Consolas", 9);

            // ADD RIGHT PANEL

            rightPanel.Controls.Add(rdpClient);
            rightPanel.Controls.Add(rdpHeader);
            rightPanel.Controls.Add(rtbLog);

            Controls.Add(rightPanel);
            Controls.Add(leftPanel);

            SetSocketUiState(false);
            SetRdpUiState(false);

            AddLog("Lab 3 initialized.");

            ResumeLayout(false);
        }

        // =====================================
        // 5. TCP SOCKET CONNECTION
        // =====================================

        private void BtnConnectSocket_Click(
            object sender,
            EventArgs e)
        {
            if (isSocketConnected)
                return;

            int port;

            if (!int.TryParse(txtPort.Text.Trim(), out port) ||
                port < 1 || port > 65535)
            {
                MessageBox.Show("Port khong hop le!");
                return;
            }

            try
            {
                TcpClient client = new TcpClient();

                client.Connect(txtIp.Text.Trim(), port);

                NetworkStream newStream = client.GetStream();

                StreamReader newReader = new StreamReader(
                    newStream,
                    Encoding.UTF8
                );

                StreamWriter newWriter = new StreamWriter(
                    newStream,
                    new UTF8Encoding(false)
                );

                newWriter.AutoFlush = true;

                lock (ioLock)
                {
                    tcpClient = client;
                    stream = newStream;
                    reader = newReader;
                    writer = newWriter;

                    isSocketConnected = true;
                }

                // SUA LOI AMBIGUOUS THREAD
                receiveThread = new Thread(
                    new ThreadStart(delegate
                    {
                        ReceiveLoop(client, newReader);
                    })
                );

                receiveThread.IsBackground = true;
                receiveThread.Start();

                SetSocketUiState(true);

                AddLog(
                    "Connected to Server: " +
                    txtIp.Text.Trim() + ":" + port
                );
            }
            catch (Exception ex)
            {
                AddLog("Socket connection error: " + ex.Message);

                CloseSocket();
                SetSocketUiState(false);
            }
        }

        // =====================================
        // 6. NHAN DU LIEU TU SERVER
        // =====================================

        private void ReceiveLoop(
            TcpClient client,
            StreamReader currentReader)
        {
            try
            {
                while (true)
                {
                    if (!IsCurrentConnection(client))
                        break;

                    string data = currentReader.ReadLine();

                    if (data == null)
                        break;

                    AddLog("Server: " + data);
                }
            }
            catch (Exception ex)
            {
                if (IsCurrentConnection(client))
                {
                    AddLog("Receive error: " + ex.Message);
                }
            }
            finally
            {
                bool closed = CloseSocket(client);

                if (closed)
                {
                    AddLog("Socket disconnected.");
                    SetSocketUiState(false);
                }
            }
        }

        private bool IsCurrentConnection(TcpClient client)
        {
            lock (ioLock)
            {
                return tcpClient == client &&
                       isSocketConnected;
            }
        }

        // =====================================
        // 7. GUI LENH CHO SERVER
        // =====================================

        private void SendCommand(string command)
        {
            try
            {
                lock (ioLock)
                {
                    if (!isSocketConnected || writer == null)
                    {
                        AddLog("Please connect to Server first.");
                        return;
                    }

                    writer.WriteLine(command);
                }

                AddLog("Sent command: " + command);
            }
            catch (Exception ex)
            {
                AddLog("Send error: " + ex.Message);

                CloseSocket();
                SetSocketUiState(false);
            }
        }

        // =====================================
        // 8. NGAT SOCKET
        // =====================================

        private void BtnDisconnectSocket_Click(
            object sender,
            EventArgs e)
        {
            CloseSocket();

            SetSocketUiState(false);

            AddLog("Socket disconnected by user.");
        }

        private bool CloseSocket(TcpClient expectedClient = null)
        {
            TcpClient oldClient;
            StreamReader oldReader;
            StreamWriter oldWriter;
            NetworkStream oldStream;

            lock (ioLock)
            {
                if (expectedClient != null &&
                    tcpClient != expectedClient)
                {
                    return false;
                }

                oldClient = tcpClient;
                oldReader = reader;
                oldWriter = writer;
                oldStream = stream;

                tcpClient = null;
                reader = null;
                writer = null;
                stream = null;

                isSocketConnected = false;
            }

            try
            {
                oldClient?.Close();
            }
            catch { }

            try
            {
                oldReader?.Dispose();
            }
            catch { }

            try
            {
                oldWriter?.Dispose();
            }
            catch { }

            try
            {
                oldStream?.Dispose();
            }
            catch { }

            return true;
        }

        // =====================================
        // 9. SOCKET UI STATE
        // =====================================

        private void SetSocketUiState(bool connected)
        {
            RunOnUI(delegate
            {
                lblSocketStatus.Text = connected
                    ? "Socket: Connected"
                    : "Socket: Disconnected";

                lblSocketStatus.ForeColor = connected
                    ? Color.Green
                    : Color.Red;

                btnConnectSocket.Enabled = !connected;
                btnDisconnectSocket.Enabled = connected;

                btnRestart.Enabled = connected;
                btnMute.Enabled = connected;
                btnVolUp.Enabled = connected;
                btnVolDown.Enabled = connected;
            });
        }

        // =====================================
        // 10. REMOTE DESKTOP
        // =====================================

        private void BtnConnectRdp_Click(
            object sender,
            EventArgs e)
        {
            string ip = txtIp.Text.Trim();

            if (string.IsNullOrWhiteSpace(ip))
            {
                MessageBox.Show("Vui long nhap IP Address.");
                return;
            }

            try
            {
                if (rdpClient.Connected != 0)
                    rdpClient.Disconnect();

                rdpClient.Server = ip;

                if (!string.IsNullOrWhiteSpace(txtRdpUser.Text))
                {
                    rdpClient.UserName = txtRdpUser.Text.Trim();
                }

                rdpClient.AdvancedSettings7.RDPPort = 3389;

                rdpClient.AdvancedSettings7.EnableCredSspSupport = true;

                rdpClient.Connect();

                lblRdpStatus.Text = "RDP: Connecting...";
                lblRdpStatus.ForeColor = Color.DarkOrange;

                btnConnectRdp.Enabled = false;
                btnDisconnectRdp.Enabled = true;

                AddLog("RDP connection requested: " + ip);
            }
            catch (Exception ex)
            {
                AddLog("RDP error: " + ex.Message);

                SetRdpUiState(false);

                MessageBox.Show(
                    "RDP connection error:\n" + ex.Message
                );
            }
        }

        private void BtnDisconnectRdp_Click(
            object sender,
            EventArgs e)
        {
            CloseRdp();

            SetRdpUiState(false);

            AddLog("RDP disconnected by user.");
        }

        private void RdpClient_OnConnected(
            object sender,
            EventArgs e)
        {
            SetRdpUiState(true);

            AddLog("RDP connected successfully.");
        }

        private void RdpClient_OnDisconnected(
            object sender,
            IMsTscAxEvents_OnDisconnectedEvent e)
        {
            SetRdpUiState(false);

            AddLog("RDP disconnected. Code: " + e.discReason);
        }

        private void SetRdpUiState(bool connected)
        {
            RunOnUI(delegate
            {
                lblRdpStatus.Text = connected
                    ? "RDP: Connected"
                    : "RDP: Disconnected";

                lblRdpStatus.ForeColor = connected
                    ? Color.Green
                    : Color.Red;

                btnConnectRdp.Enabled = !connected;
                btnDisconnectRdp.Enabled = connected;
            });
        }

        private void CloseRdp()
        {
            try
            {
                if (rdpClient != null && rdpClient.Connected != 0)
                {
                    rdpClient.Disconnect();
                }
            }
            catch (Exception ex)
            {
                AddLog("RDP close error: " + ex.Message);
            }
        }

        // =====================================
        // 11. KEYBOARD TEST
        // =====================================

        private void BtnStartKeylog_Click(
            object sender,
            EventArgs e)
        {
            if (isKeylogRunning)
                return;

            isKeylogRunning = true;

            txtInputTest.Clear();
            txtKeyboardTest.Clear();

            txtInputTest.Enabled = true;

            btnStartKeylog.Enabled = false;
            btnStopKeylog.Enabled = true;

            txtInputTest.Focus();

            AddLog(
                "Keyboard test started. " +
                "Only the test textbox is monitored."
            );
        }

        private void BtnStopKeylog_Click(
            object sender,
            EventArgs e)
        {
            isKeylogRunning = false;

            txtInputTest.Enabled = false;

            btnStartKeylog.Enabled = true;
            btnStopKeylog.Enabled = false;

            AddLog("Keyboard test stopped.");
        }

        // CHI GHI NHAN PHIM TRONG O KIEM THU

        private void TxtInputTest_KeyPress(
            object sender,
            KeyPressEventArgs e)
        {
            if (!isKeylogRunning)
                return;

            if (char.IsControl(e.KeyChar))
                return;

            txtKeyboardTest.AppendText(e.KeyChar.ToString());
        }

        private void TxtInputTest_KeyDown(
            object sender,
            KeyEventArgs e)
        {
            if (!isKeylogRunning)
                return;

            if (e.KeyCode == Keys.Back)
            {
                if (txtKeyboardTest.Text.Length > 0)
                {
                    txtKeyboardTest.Text =
                        txtKeyboardTest.Text.Substring(
                            0,
                            txtKeyboardTest.Text.Length - 1
                        );
                }
            }
            else if (e.KeyCode == Keys.Enter)
            {
                txtKeyboardTest.AppendText(
                    Environment.NewLine
                );
            }
        }

        // =====================================
        // 12. LOG
        // =====================================

        private void AddLog(string message)
        {
            RunOnUI(delegate
            {
                if (rtbLog == null || rtbLog.IsDisposed)
                    return;

                string time = DateTime.Now.ToString("HH:mm:ss");

                rtbLog.AppendText(
                    "[" + time + "] " +
                    message +
                    Environment.NewLine
                );

                rtbLog.ScrollToCaret();
            });
        }

        // =====================================
        // 13. UI THREAD
        // =====================================

        private void RunOnUI(Action action)
        {
            if (isClosing ||
                IsDisposed ||
                Disposing ||
                !IsHandleCreated)
                return;

            try
            {
                if (InvokeRequired)
                    BeginInvoke(action);
                else
                    action();
            }
            catch (ObjectDisposedException)
            {
            }
            catch (InvalidOperationException)
            {
            }
        }

        // =====================================
        // 14. CLEANUP
        // =====================================

        public void Cleanup()
        {
            if (isClosing)
                return;

            isClosing = true;

            isKeylogRunning = false;

            CloseSocket();

            CloseRdp();

            try
            {
                if (rdpClient != null)
                {
                    rdpClient.OnConnected -= RdpClient_OnConnected;

                    rdpClient.OnDisconnected -= RdpClient_OnDisconnected;

                    rdpClient.Dispose();

                    rdpClient = null;
                }
            }
            catch
            {
            }
        }

        // =====================================
        // 15. DISPOSE
        // =====================================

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

