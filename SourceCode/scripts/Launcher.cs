using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Windows.Forms;

namespace BalikHubPortable
{
    public class LauncherForm : Form
    {
        private Process nodeProcess;
        private Label lblTitle;
        private Label lblSubtitle;
        private Label lblStatus;
        private Label lblPort;
        private Button btnOpenBrowser;
        private Button btnStop;
        private System.Windows.Forms.Timer pollTimer;
        private int selectedPort = 3000;
        private string appBaseDir;
        private bool browserOpened = false;

        [STAThread]
        public static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new LauncherForm());
        }

        public LauncherForm()
        {
            this.appBaseDir = AppDomain.CurrentDomain.BaseDirectory;
            InitializeUI();
            FindAvailablePort();
            StartServer();
        }

        private void InitializeUI()
        {
            this.Text = "BalikHub — Portable System Launcher";
            this.Size = new Size(500, 310);
            this.StartPosition = FormStartPosition.CenterScreen;
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.BackColor = Color.FromArgb(248, 250, 252); // Stone / Slate-50

            // Header Banner
            Panel topPanel = new Panel();
            topPanel.Dock = DockStyle.Top;
            topPanel.Height = 75;
            topPanel.BackColor = Color.FromArgb(15, 23, 42); // Navy 900
            this.Controls.Add(topPanel);

            lblTitle = new Label();
            lblTitle.Text = "BalikHub Guidance Office";
            lblTitle.Font = new Font("Segoe UI", 14, FontStyle.Bold);
            lblTitle.ForeColor = Color.White;
            lblTitle.Location = new Point(20, 15);
            lblTitle.AutoSize = true;
            topPanel.Controls.Add(lblTitle);

            lblSubtitle = new Label();
            lblSubtitle.Text = "Portable Lost & Found System — USB Edition";
            lblSubtitle.Font = new Font("Segoe UI", 9, FontStyle.Regular);
            lblSubtitle.ForeColor = Color.FromArgb(148, 163, 184); // Slate 400
            lblSubtitle.Location = new Point(22, 42);
            lblSubtitle.AutoSize = true;
            topPanel.Controls.Add(lblSubtitle);

            // Body status
            Label lblStatusHeader = new Label();
            lblStatusHeader.Text = "Server Status:";
            lblStatusHeader.Font = new Font("Segoe UI", 10, FontStyle.Bold);
            lblStatusHeader.ForeColor = Color.FromArgb(51, 65, 85);
            lblStatusHeader.Location = new Point(22, 95);
            lblStatusHeader.AutoSize = true;
            this.Controls.Add(lblStatusHeader);

            lblStatus = new Label();
            lblStatus.Text = "🟡 Starting portable server...";
            lblStatus.Font = new Font("Segoe UI", 10, FontStyle.Regular);
            lblStatus.ForeColor = Color.FromArgb(180, 83, 9); // Amber
            lblStatus.Location = new Point(125, 95);
            lblStatus.AutoSize = true;
            this.Controls.Add(lblStatus);

            lblPort = new Label();
            lblPort.Text = "Local Address: Initializing...";
            lblPort.Font = new Font("Segoe UI", 9, FontStyle.Regular);
            lblPort.ForeColor = Color.FromArgb(100, 116, 139);
            lblPort.Location = new Point(22, 125);
            lblPort.AutoSize = true;
            this.Controls.Add(lblPort);

            Label lblNote = new Label();
            lblNote.Text = "💡 Tip: Data is saved directly to the USB drive. Close this window when done.";
            lblNote.Font = new Font("Segoe UI", 8.5f, FontStyle.Italic);
            lblNote.ForeColor = Color.FromArgb(100, 116, 139);
            lblNote.Location = new Point(22, 160);
            lblNote.Size = new Size(440, 30);
            this.Controls.Add(lblNote);

            // Buttons
            btnOpenBrowser = new Button();
            btnOpenBrowser.Text = "🌐 Open in Browser";
            btnOpenBrowser.Font = new Font("Segoe UI", 10, FontStyle.Bold);
            btnOpenBrowser.BackColor = Color.FromArgb(37, 99, 235); // Blue 600
            btnOpenBrowser.ForeColor = Color.White;
            btnOpenBrowser.FlatStyle = FlatStyle.Flat;
            btnOpenBrowser.FlatAppearance.BorderSize = 0;
            btnOpenBrowser.Location = new Point(22, 205);
            btnOpenBrowser.Size = new Size(220, 42);
            btnOpenBrowser.Cursor = Cursors.Hand;
            btnOpenBrowser.Enabled = false;
            btnOpenBrowser.Click += new EventHandler(BtnOpenBrowser_Click);
            this.Controls.Add(btnOpenBrowser);

            btnStop = new Button();
            btnStop.Text = "⏹ Stop & Exit";
            btnStop.Font = new Font("Segoe UI", 9.5f, FontStyle.Regular);
            btnStop.BackColor = Color.FromArgb(226, 232, 240); // Slate 200
            btnStop.ForeColor = Color.FromArgb(30, 41, 59);
            btnStop.FlatStyle = FlatStyle.Flat;
            btnStop.FlatAppearance.BorderSize = 0;
            btnStop.Location = new Point(260, 205);
            btnStop.Size = new Size(200, 42);
            btnStop.Cursor = Cursors.Hand;
            btnStop.Click += new EventHandler(BtnStop_Click);
            this.Controls.Add(btnStop);

            this.FormClosing += new FormClosingEventHandler(LauncherForm_FormClosing);

            // Polling timer
            pollTimer = new System.Windows.Forms.Timer();
            pollTimer.Interval = 500;
            pollTimer.Tick += new EventHandler(PollTimer_Tick);
        }

        private void FindAvailablePort()
        {
            for (int port = 3000; port <= 3020; port++)
            {
                if (IsPortAvailable(port))
                {
                    this.selectedPort = port;
                    break;
                }
            }
        }

        private bool IsPortAvailable(int port)
        {
            try
            {
                TcpListener listener = new TcpListener(IPAddress.Loopback, port);
                listener.Start();
                listener.Stop();
                return true;
            }
            catch
            {
                return false;
            }
        }

        private void StartServer()
        {
            try
            {
                string nodeExe = Path.Combine(appBaseDir, "runtime", "node.exe");
                if (!File.Exists(nodeExe))
                {
                    // Fallback to system node
                    nodeExe = "node.exe";
                }

                string serverCjs = Path.Combine(appBaseDir, "app", "server.cjs");
                string appDir = Path.Combine(appBaseDir, "app");
                string dbPath = Path.Combine(appBaseDir, "database", "dev.db");

                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = nodeExe;
                psi.Arguments = "\"" + serverCjs + "\"";
                psi.WorkingDirectory = appDir;
                psi.CreateNoWindow = true;
                psi.UseShellExecute = false;

                psi.EnvironmentVariables["NODE_ENV"] = "production";
                psi.EnvironmentVariables["PORT"] = this.selectedPort.ToString();
                if (File.Exists(dbPath))
                {
                    psi.EnvironmentVariables["DATABASE_URL"] = "file:" + dbPath.Replace('\\', '/');
                }

                lblPort.Text = "Local Address: http://localhost:" + this.selectedPort;

                nodeProcess = Process.Start(psi);
                pollTimer.Start();
            }
            catch (Exception ex)
            {
                lblStatus.Text = "❌ Failed to start server";
                lblStatus.ForeColor = Color.Red;
                MessageBox.Show("Error starting local server:\n" + ex.Message, "BalikHub Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void PollTimer_Tick(object sender, EventArgs e)
        {
            try
            {
                string url = "http://localhost:" + selectedPort + "/";
                HttpWebRequest request = (HttpWebRequest)WebRequest.Create(url);
                request.Timeout = 1000;
                request.Method = "GET";

                using (HttpWebResponse response = (HttpWebResponse)request.GetResponse())
                {
                    if (response.StatusCode == HttpStatusCode.OK)
                    {
                        pollTimer.Stop();
                        lblStatus.Text = "🟢 Online and Ready!";
                        lblStatus.ForeColor = Color.FromArgb(22, 101, 52); // Green 800
                        btnOpenBrowser.Enabled = true;

                        if (!browserOpened)
                        {
                            browserOpened = true;
                            OpenInBrowser();
                        }
                    }
                }
            }
            catch
            {
                // still starting up
            }
        }

        private void OpenInBrowser()
        {
            try
            {
                string url = "http://localhost:" + selectedPort;
                Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                MessageBox.Show("Failed to open browser automatically:\n" + ex.Message + "\n\nPlease open your browser manually and visit: http://localhost:" + selectedPort, "BalikHub", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }

        private void BtnOpenBrowser_Click(object sender, EventArgs e)
        {
            OpenInBrowser();
        }

        private void BtnStop_Click(object sender, EventArgs e)
        {
            this.Close();
        }

        private void LauncherForm_FormClosing(object sender, FormClosingEventArgs e)
        {
            pollTimer.Stop();
            KillServerProcess();
        }

        private void KillServerProcess()
        {
            try
            {
                if (nodeProcess != null && !nodeProcess.HasExited)
                {
                    // Kill process tree on Windows
                    ProcessStartInfo killPsi = new ProcessStartInfo("taskkill", "/F /T /PID " + nodeProcess.Id);
                    killPsi.CreateNoWindow = true;
                    killPsi.UseShellExecute = false;
                    Process killProc = Process.Start(killPsi);
                    if (killProc != null)
                    {
                        killProc.WaitForExit(1500);
                    }

                    if (!nodeProcess.HasExited)
                    {
                        nodeProcess.Kill();
                    }
                }
            }
            catch
            {
                // Process already terminated
            }
        }
    }
}
