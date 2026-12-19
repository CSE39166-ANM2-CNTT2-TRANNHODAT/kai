
using System;
using System.Windows.Forms;

namespace LTM_TongHop_Client
{
    public partial class Form1 : Form
    {
        private TabControl _tabs;

        private Lab1CalcControl _lab1;
        private Lab2ChatControl _lab2;
        private Lab3RemoteControl _lab3;

        public Form1()
        {
            InitializeComponent();

            Text = "LTM Tổng Hợp Client (Bài 1 - 2 - 3)";
            Width = 1150;
            Height = 700;
            StartPosition = FormStartPosition.CenterScreen;

            _tabs = new TabControl();
            _tabs.Dock = DockStyle.Fill;

            TabPage p1 = new TabPage("Bài 1: Tính toán & Số");
            TabPage p2 = new TabPage("Bài 2: Chat & File");
            TabPage p3 = new TabPage("Bài 3: Remote & RDP");

            _lab1 = new Lab1CalcControl();
            _lab1.Dock = DockStyle.Fill;

            _lab2 = new Lab2ChatControl();
            _lab2.Dock = DockStyle.Fill;

            _lab3 = new Lab3RemoteControl();
            _lab3.Dock = DockStyle.Fill;

            p1.Controls.Add(_lab1);
            p2.Controls.Add(_lab2);
            p3.Controls.Add(_lab3);

            _tabs.TabPages.Add(p1);
            _tabs.TabPages.Add(p2);
            _tabs.TabPages.Add(p3);

            Controls.Add(_tabs);

            FormClosing += Form1_FormClosing;
        }

        private void Form1_FormClosing(object sender, FormClosingEventArgs e)
        {
            _lab1?.Cleanup();
            _lab2?.Cleanup();

            // Tạm thời chưa gọi Cleanup của Lab3
            // vì Lab3RemoteControl chưa có phương thức này.
        }
    }
}
