
using System;
using System.Drawing;
using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace LTM_TongHop_Client
{
    public partial class Lab1CalcControl : UserControl
    {
        private TextBox txtIp, txtPort, txtA, txtB, txtNum;
        private ComboBox cmbOp;
        private Button btnConnect, btnCalc, btnCheck;
        private RichTextBox rtbLog;

        private TcpClient _client;
        private NetworkStream _stream;
        private StreamReader _reader;
        private StreamWriter _writer;
        private Thread _thread;

        private readonly object _sendLock = new object();
        private volatile bool _connected = false;

        public Lab1CalcControl()
        {
            BuildUi();
            SetState(false);
        }

        // =================================
        // 1. THIET KE GIAO DIEN
        // =================================

        private void BuildUi()
        {
            Padding = new Padding(10);

            Label lblConn = new Label();
            lblConn.Text = "IP / Port:";
            lblConn.SetBounds(10, 14, 65, 22);

            txtIp = new TextBox();
            txtIp.Text = "127.0.0.1";
            txtIp.SetBounds(80, 12, 120, 24);

            txtPort = new TextBox();
            txtPort.Text = "1308";
            txtPort.SetBounds(206, 12, 70, 24);

            btnConnect = new Button();
            btnConnect.Text = "Connect";
            btnConnect.SetBounds(284, 11, 90, 26);
            btnConnect.Click += BtnConnect_Click;

            Label lblCalc = new Label();
            lblCalc.Text = "Phép toán:";
            lblCalc.SetBounds(10, 54, 70, 22);

            txtA = new TextBox();
            txtA.Text = "10";
            txtA.SetBounds(80, 52, 70, 24);

            cmbOp = new ComboBox();
            cmbOp.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbOp.SetBounds(156, 52, 55, 24);
            cmbOp.Items.AddRange(new object[] { "+", "-", "*", "/" });
            cmbOp.SelectedIndex = 0;

            txtB = new TextBox();
            txtB.Text = "5";
            txtB.SetBounds(217, 52, 70, 24);

            btnCalc = new Button();
            btnCalc.Text = "Tính";
            btnCalc.SetBounds(295, 51, 80, 26);
            btnCalc.Click += BtnCalc_Click;

            Label lblNum = new Label();
            lblNum.Text = "Số kiểm tra:";
            lblNum.SetBounds(10, 94, 75, 22);

            txtNum = new TextBox();
            txtNum.Text = "17";
            txtNum.SetBounds(90, 92, 120, 24);

            btnCheck = new Button();
            btnCheck.Text = "Chẵn/Lẻ/NT";
            btnCheck.SetBounds(218, 91, 110, 26);
            btnCheck.Click += BtnCheck_Click;

            rtbLog = new RichTextBox();
            rtbLog.ReadOnly = true;
            rtbLog.Font = new Font("Consolas", 9.5F);
            rtbLog.SetBounds(10, 132, 760, 360);

            rtbLog.Anchor = AnchorStyles.Top |
                            AnchorStyles.Bottom |
                            AnchorStyles.Left |
                            AnchorStyles.Right;

            Controls.AddRange(new Control[]
            {
                lblConn,
                txtIp,
                txtPort,
                btnConnect,
                lblCalc,
                txtA,
                cmbOp,
                txtB,
                btnCalc,
                lblNum,
                txtNum,
                btnCheck,
                rtbLog
            });
        }

        // =================================
        // 2. KET NOI SERVER
        // =================================

        private void BtnConnect_Click(object sender, EventArgs e)
        {
            if (_connected)
            {
                Cleanup();
                SetState(false);
                Log("Đã ngắt kết nối Server.");
                return;
            }

            int port;

            if (!int.TryParse(txtPort.Text.Trim(), out port) ||
                port < 1 || port > 65535)
            {
                MessageBox.Show("Port không hợp lệ!");
                return;
            }

            try
            {
                _client = new TcpClient();

                _client.Connect(txtIp.Text.Trim(), port);

                _stream = _client.GetStream();

                _reader = new StreamReader(
                    _stream,
                    new UTF8Encoding(false)
                );

                _writer = new StreamWriter(
                    _stream,
                    new UTF8Encoding(false)
                );

                _writer.AutoFlush = true;

                _connected = true;

                SetState(true);

                _thread = new Thread(ReceiveLoop);
                _thread.IsBackground = true;
                _thread.Start();

                Log("Đã kết nối Lab 1 Server.");
            }
            catch (Exception ex)
            {
                Cleanup();
                SetState(false);

                MessageBox.Show("Lỗi kết nối: " + ex.Message);
            }
        }

        // =================================
        // 3. GUI YEU CAU TINH TOAN
        // =================================

        private void BtnCalc_Click(object sender, EventArgs e)
        {
            double a, b;

            if (!double.TryParse(txtA.Text.Trim(), out a))
            {
                MessageBox.Show("Số A không hợp lệ!");
                return;
            }

            if (!double.TryParse(txtB.Text.Trim(), out b))
            {
                MessageBox.Show("Số B không hợp lệ!");
                return;
            }

            if (cmbOp.Text == "/" && b == 0)
            {
                MessageBox.Show("Không thể chia cho 0!");
                return;
            }

            string msg = "CALC|" +
                         txtA.Text.Trim() + "|" +
                         cmbOp.Text + "|" +
                         txtB.Text.Trim();

            Send(msg);
        }

        // =================================
        // 4. GUI YEU CAU KIEM TRA SO
        // =================================

        private void BtnCheck_Click(object sender, EventArgs e)
        {
            int n;

            if (!int.TryParse(txtNum.Text.Trim(), out n))
            {
                MessageBox.Show("Vui lòng nhập số nguyên hợp lệ!");
                return;
            }

            Send("CHECK|" + n);
        }

        // =================================
        // 5. GUI DU LIEU DEN SERVER
        // =================================

        private void Send(string msg)
        {
            try
            {
                lock (_sendLock)
                {
                    if (!_connected || _writer == null)
                    {
                        Log("Chưa kết nối Server!");
                        return;
                    }

                    _writer.WriteLine(msg);
                    _writer.Flush();
                }

                Log("Gửi: " + msg);
            }
            catch (Exception ex)
            {
                Log("Lỗi gửi dữ liệu: " + ex.Message);

                Cleanup();
                SetState(false);
            }
        }

        // =================================
        // 6. NHAN PHAN HOI TU SERVER
        // =================================

        private void ReceiveLoop()
        {
            try
            {
                string line;

                while (_connected &&
                       (line = _reader.ReadLine()) != null)
                {
                    Log("Server: " + line);
                }

                if (_connected)
                {
                    Log("Server đã đóng kết nối.");
                }
            }
            catch (Exception ex)
            {
                if (_connected)
                {
                    Log("Lỗi nhận dữ liệu: " + ex.Message);
                }
            }
            finally
            {
                Cleanup();

                RunUi(delegate
                {
                    SetState(false);
                });
            }
        }

        // =================================
        // 7. CAP NHAT TRANG THAI
        // =================================

        private void SetState(bool on)
        {
            btnConnect.Text = on ? "Disconnect" : "Connect";

            btnCalc.Enabled = on;
            btnCheck.Enabled = on;

            txtIp.Enabled = !on;
            txtPort.Enabled = !on;
        }

        // =================================
        // 8. HIEN THI LOG
        // =================================

        private void Log(string message)
        {
            RunUi(delegate
            {
                if (rtbLog == null || rtbLog.IsDisposed)
                    return;

                rtbLog.AppendText(
                    "[" + DateTime.Now.ToString("HH:mm:ss") +
                    "] " + message +
                    Environment.NewLine
                );

                rtbLog.ScrollToCaret();
            });
        }

        // =================================
        // 9. CAP NHAT GIAO DIEN
        // =================================

        private void RunUi(Action action)
        {
            if (IsDisposed || Disposing || !IsHandleCreated)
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

        // =================================
        // 10. DONG KET NOI
        // =================================

        public void Cleanup()
        {
            lock (_sendLock)
            {
                _connected = false;

                try
                {
                    _client?.Close();
                }
                catch { }

                try
                {
                    _reader?.Dispose();
                }
                catch { }

                try
                {
                    _writer?.Dispose();
                }
                catch { }

                try
                {
                    _stream?.Dispose();
                }
                catch { }

                _client = null;
                _stream = null;
                _reader = null;
                _writer = null;
            }
        }

        // =================================
        // 11. GIAI PHONG TAI NGUYEN
        // =================================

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

