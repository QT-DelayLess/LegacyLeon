namespace LegacyLeon
{
    partial class MainForm
    {
        private System.ComponentModel.IContainer components = null;

        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        #region Windows Form Designer generated code

        private void InitializeComponent()
        {
            this.pnlHeader = new System.Windows.Forms.Panel();
            this.lblTitle = new System.Windows.Forms.Label();
            this.lblSubtitle = new System.Windows.Forms.Label();
            this.lblOsBadge = new System.Windows.Forms.Label();
            this.lblAdminBadge = new System.Windows.Forms.Label();
            this.tabStrip = new LegacyLeon.Controls.AeroTabStrip();
            this.pnlContent = new System.Windows.Forms.Panel();
            this.pnlBottom = new System.Windows.Forms.Panel();
            this.progressBar = new LegacyLeon.Controls.AeroProgressBar();
            this.rtbLog = new System.Windows.Forms.RichTextBox();
            this.pnlLogToolbar = new System.Windows.Forms.Panel();
            this.lblLogHeader = new System.Windows.Forms.Label();
            this.btnOpenToolsFolder = new LegacyLeon.Controls.AeroButton();
            this.btnCopyLog = new LegacyLeon.Controls.AeroButton();
            this.btnClearLog = new LegacyLeon.Controls.AeroButton();
            this.pnlHeader.SuspendLayout();
            this.pnlBottom.SuspendLayout();
            this.pnlLogToolbar.SuspendLayout();
            this.SuspendLayout();
            // 
            // pnlHeader
            // 
            this.pnlHeader.BackColor = System.Drawing.Color.Transparent;
            this.pnlHeader.Controls.Add(this.lblAdminBadge);
            this.pnlHeader.Controls.Add(this.lblOsBadge);
            this.pnlHeader.Controls.Add(this.lblSubtitle);
            this.pnlHeader.Controls.Add(this.lblTitle);
            this.pnlHeader.Dock = System.Windows.Forms.DockStyle.Top;
            this.pnlHeader.Location = new System.Drawing.Point(0, 0);
            this.pnlHeader.Name = "pnlHeader";
            this.pnlHeader.Size = new System.Drawing.Size(914, 68);
            this.pnlHeader.TabIndex = 0;
            this.pnlHeader.Paint += new System.Windows.Forms.PaintEventHandler(this.pnlHeader_Paint);
            // 
            // lblTitle
            // 
            this.lblTitle.AutoSize = true;
            this.lblTitle.Font = new System.Drawing.Font("Segoe UI", 15.75F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
            this.lblTitle.ForeColor = System.Drawing.Color.White;
            this.lblTitle.Location = new System.Drawing.Point(16, 10);
            this.lblTitle.Name = "lblTitle";
            this.lblTitle.Size = new System.Drawing.Size(161, 30);
            this.lblTitle.TabIndex = 0;
            this.lblTitle.Text = "LEGACYLEON";
            // 
            // lblSubtitle
            // 
            this.lblSubtitle.AutoSize = true;
            this.lblSubtitle.Font = new System.Drawing.Font("Segoe UI", 8.5F);
            this.lblSubtitle.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(224)))), ((int)(((byte)(242)))), ((int)(((byte)(254)))));
            this.lblSubtitle.Location = new System.Drawing.Point(18, 41);
            this.lblSubtitle.Name = "lblSubtitle";
            this.lblSubtitle.Size = new System.Drawing.Size(325, 15);
            this.lblSubtitle.TabIndex = 1;
            this.lblSubtitle.Text = "Windows XP & Vista Modernization & System Provisioning Suite";
            this.lblSubtitle.UseMnemonic = false;
            // 
            // lblOsBadge
            // 
            this.lblOsBadge.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
            this.lblOsBadge.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(14)))), ((int)(((byte)(165)))), ((int)(((byte)(233)))));
            this.lblOsBadge.Font = new System.Drawing.Font("Segoe UI", 8.25F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
            this.lblOsBadge.ForeColor = System.Drawing.Color.White;
            this.lblOsBadge.Location = new System.Drawing.Point(620, 12);
            this.lblOsBadge.Name = "lblOsBadge";
            this.lblOsBadge.Padding = new System.Windows.Forms.Padding(6, 3, 6, 3);
            this.lblOsBadge.Size = new System.Drawing.Size(280, 22);
            this.lblOsBadge.TabIndex = 2;
            this.lblOsBadge.Text = "OS: Detecting...";
            this.lblOsBadge.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;
            // 
            // lblAdminBadge
            // 
            this.lblAdminBadge.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
            this.lblAdminBadge.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(16)))), ((int)(((byte)(185)))), ((int)(((byte)(129)))));
            this.lblAdminBadge.Font = new System.Drawing.Font("Segoe UI", 8.25F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
            this.lblAdminBadge.ForeColor = System.Drawing.Color.White;
            this.lblAdminBadge.Location = new System.Drawing.Point(740, 38);
            this.lblAdminBadge.Name = "lblAdminBadge";
            this.lblAdminBadge.Padding = new System.Windows.Forms.Padding(6, 2, 6, 2);
            this.lblAdminBadge.Size = new System.Drawing.Size(160, 20);
            this.lblAdminBadge.TabIndex = 3;
            this.lblAdminBadge.Text = "Administrator Active";
            this.lblAdminBadge.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;
            // 
            // tabStrip
            // 
            this.tabStrip.BackColor = System.Drawing.Color.Transparent;
            this.tabStrip.Cursor = System.Windows.Forms.Cursors.Hand;
            this.tabStrip.Dock = System.Windows.Forms.DockStyle.Top;
            this.tabStrip.Font = new System.Drawing.Font("Segoe UI", 9.25F, System.Drawing.FontStyle.Bold);
            this.tabStrip.Location = new System.Drawing.Point(0, 68);
            this.tabStrip.Name = "tabStrip";
            this.tabStrip.SelectedIndex = 0;
            this.tabStrip.Size = new System.Drawing.Size(914, 42);
            this.tabStrip.TabIndex = 1;
            this.tabStrip.SelectedIndexChanged += new System.EventHandler(this.tabStrip_SelectedIndexChanged);
            // 
            // pnlContent
            // 
            this.pnlContent.BackColor = System.Drawing.Color.Transparent;
            this.pnlContent.Dock = System.Windows.Forms.DockStyle.Fill;
            this.pnlContent.Location = new System.Drawing.Point(0, 110);
            this.pnlContent.Name = "pnlContent";
            this.pnlContent.Padding = new System.Windows.Forms.Padding(12, 8, 12, 8);
            this.pnlContent.Size = new System.Drawing.Size(914, 382);
            this.pnlContent.TabIndex = 2;
            // 
            // pnlBottom
            // 
            this.pnlBottom.BackColor = System.Drawing.Color.Transparent;
            this.pnlBottom.Controls.Add(this.rtbLog);
            this.pnlBottom.Controls.Add(this.pnlLogToolbar);
            this.pnlBottom.Controls.Add(this.progressBar);
            this.pnlBottom.Dock = System.Windows.Forms.DockStyle.Bottom;
            this.pnlBottom.Location = new System.Drawing.Point(0, 492);
            this.pnlBottom.Name = "pnlBottom";
            this.pnlBottom.Padding = new System.Windows.Forms.Padding(12, 0, 12, 10);
            this.pnlBottom.Size = new System.Drawing.Size(914, 184);
            this.pnlBottom.TabIndex = 3;
            // 
            // progressBar
            // 
            this.progressBar.BackColor = System.Drawing.Color.Transparent;
            this.progressBar.BorderRadius = 5;
            this.progressBar.Dock = System.Windows.Forms.DockStyle.Top;
            this.progressBar.Font = new System.Drawing.Font("Segoe UI", 8.25F, System.Drawing.FontStyle.Bold);
            this.progressBar.Location = new System.Drawing.Point(12, 0);
            this.progressBar.Maximum = 100;
            this.progressBar.Minimum = 0;
            this.progressBar.Name = "progressBar";
            this.progressBar.ShowPercentage = true;
            this.progressBar.Size = new System.Drawing.Size(890, 18);
            this.progressBar.TabIndex = 0;
            this.progressBar.Value = 0;
            // 
            // pnlLogToolbar
            // 
            this.pnlLogToolbar.Controls.Add(this.btnOpenToolsFolder);
            this.pnlLogToolbar.Controls.Add(this.btnCopyLog);
            this.pnlLogToolbar.Controls.Add(this.btnClearLog);
            this.pnlLogToolbar.Controls.Add(this.lblLogHeader);
            this.pnlLogToolbar.Dock = System.Windows.Forms.DockStyle.Top;
            this.pnlLogToolbar.Location = new System.Drawing.Point(12, 18);
            this.pnlLogToolbar.Name = "pnlLogToolbar";
            this.pnlLogToolbar.Size = new System.Drawing.Size(890, 30);
            this.pnlLogToolbar.TabIndex = 1;
            // 
            // lblLogHeader
            // 
            this.lblLogHeader.AutoSize = true;
            this.lblLogHeader.Font = new System.Drawing.Font("Segoe UI", 9F, System.Drawing.FontStyle.Bold);
            this.lblLogHeader.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(15)))), ((int)(((byte)(23)))), ((int)(((byte)(42)))));
            this.lblLogHeader.Location = new System.Drawing.Point(2, 8);
            this.lblLogHeader.Name = "lblLogHeader";
            this.lblLogHeader.Size = new System.Drawing.Size(142, 15);
            this.lblLogHeader.TabIndex = 0;
            this.lblLogHeader.Text = "Aktivite & İşlem Günlüğü";
            this.lblLogHeader.UseMnemonic = false;
            // 
            // btnOpenToolsFolder
            // 
            this.btnOpenToolsFolder.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
            this.btnOpenToolsFolder.BackColor = System.Drawing.Color.Transparent;
            this.btnOpenToolsFolder.BorderRadius = 4;
            this.btnOpenToolsFolder.Cursor = System.Windows.Forms.Cursors.Hand;
            this.btnOpenToolsFolder.CustomIcon = null;
            this.btnOpenToolsFolder.Font = new System.Drawing.Font("Segoe UI", 8.25F, System.Drawing.FontStyle.Bold);
            this.btnOpenToolsFolder.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(15)))), ((int)(((byte)(23)))), ((int)(((byte)(42)))));
            this.btnOpenToolsFolder.IsPrimary = false;
            this.btnOpenToolsFolder.IsSuccessVariant = false;
            this.btnOpenToolsFolder.Location = new System.Drawing.Point(556, 3);
            this.btnOpenToolsFolder.Name = "btnOpenToolsFolder";
            this.btnOpenToolsFolder.Size = new System.Drawing.Size(138, 24);
            this.btnOpenToolsFolder.TabIndex = 3;
            this.btnOpenToolsFolder.Text = "[KLASÖR] tools/";
            this.btnOpenToolsFolder.UseVisualStyleBackColor = false;
            this.btnOpenToolsFolder.Click += new System.EventHandler(this.btnOpenToolsFolder_Click);
            // 
            // btnCopyLog
            // 
            this.btnCopyLog.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
            this.btnCopyLog.BackColor = System.Drawing.Color.Transparent;
            this.btnCopyLog.BorderRadius = 4;
            this.btnCopyLog.Cursor = System.Windows.Forms.Cursors.Hand;
            this.btnCopyLog.CustomIcon = null;
            this.btnCopyLog.Font = new System.Drawing.Font("Segoe UI", 8.25F, System.Drawing.FontStyle.Bold);
            this.btnCopyLog.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(15)))), ((int)(((byte)(23)))), ((int)(((byte)(42)))));
            this.btnCopyLog.IsPrimary = false;
            this.btnCopyLog.IsSuccessVariant = false;
            this.btnCopyLog.Location = new System.Drawing.Point(700, 3);
            this.btnCopyLog.Name = "btnCopyLog";
            this.btnCopyLog.Size = new System.Drawing.Size(92, 24);
            this.btnCopyLog.TabIndex = 2;
            this.btnCopyLog.Text = "[KOPYALA]";
            this.btnCopyLog.UseVisualStyleBackColor = false;
            this.btnCopyLog.Click += new System.EventHandler(this.btnCopyLog_Click);
            // 
            // btnClearLog
            // 
            this.btnClearLog.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
            this.btnClearLog.BackColor = System.Drawing.Color.Transparent;
            this.btnClearLog.BorderRadius = 4;
            this.btnClearLog.Cursor = System.Windows.Forms.Cursors.Hand;
            this.btnClearLog.CustomIcon = null;
            this.btnClearLog.Font = new System.Drawing.Font("Segoe UI", 8.25F, System.Drawing.FontStyle.Bold);
            this.btnClearLog.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(15)))), ((int)(((byte)(23)))), ((int)(((byte)(42)))));
            this.btnClearLog.IsPrimary = false;
            this.btnClearLog.IsSuccessVariant = false;
            this.btnClearLog.Location = new System.Drawing.Point(798, 3);
            this.btnClearLog.Name = "btnClearLog";
            this.btnClearLog.Size = new System.Drawing.Size(90, 24);
            this.btnClearLog.TabIndex = 1;
            this.btnClearLog.Text = "[TEMİZLE]";
            this.btnClearLog.UseVisualStyleBackColor = false;
            this.btnClearLog.Click += new System.EventHandler(this.btnClearLog_Click);
            // 
            // rtbLog
            // 
            this.rtbLog.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(10)))), ((int)(((byte)(25)))), ((int)(((byte)(41)))));
            this.rtbLog.BorderStyle = System.Windows.Forms.BorderStyle.None;
            this.rtbLog.Dock = System.Windows.Forms.DockStyle.Fill;
            this.rtbLog.Font = new System.Drawing.Font("Consolas", 9F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
            this.rtbLog.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(224)))), ((int)(((byte)(242)))), ((int)(((byte)(254)))));
            this.rtbLog.Location = new System.Drawing.Point(12, 48);
            this.rtbLog.Name = "rtbLog";
            this.rtbLog.ReadOnly = true;
            this.rtbLog.ScrollBars = System.Windows.Forms.RichTextBoxScrollBars.Vertical;
            this.rtbLog.Size = new System.Drawing.Size(890, 126);
            this.rtbLog.TabIndex = 2;
            this.rtbLog.Text = "";
            // 
            // MainForm
            // 
            this.AutoScaleDimensions = new System.Drawing.SizeF(6F, 13F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.ClientSize = new System.Drawing.Size(914, 676);
            this.Controls.Add(this.pnlContent);
            this.Controls.Add(this.pnlBottom);
            this.Controls.Add(this.tabStrip);
            this.Controls.Add(this.pnlHeader);
            this.MinimumSize = new System.Drawing.Size(760, 520);
            this.Name = "MainForm";
            this.StartPosition = System.Windows.Forms.FormStartPosition.CenterScreen;
            this.Text = "LegacyLeon — Windows XP / Vista Modernization & Provisioning Utility";
            this.Load += new System.EventHandler(this.MainForm_Load);
            this.pnlHeader.ResumeLayout(false);
            this.pnlHeader.PerformLayout();
            this.pnlBottom.ResumeLayout(false);
            this.pnlLogToolbar.ResumeLayout(false);
            this.pnlLogToolbar.PerformLayout();
            this.ResumeLayout(false);

        }

        #endregion

        private System.Windows.Forms.Panel pnlHeader;
        private System.Windows.Forms.Label lblTitle;
        private System.Windows.Forms.Label lblSubtitle;
        private System.Windows.Forms.Label lblOsBadge;
        private System.Windows.Forms.Label lblAdminBadge;
        private LegacyLeon.Controls.AeroTabStrip tabStrip;
        private System.Windows.Forms.Panel pnlContent;
        private System.Windows.Forms.Panel pnlBottom;
        private LegacyLeon.Controls.AeroProgressBar progressBar;
        private System.Windows.Forms.Panel pnlLogToolbar;
        private System.Windows.Forms.Label lblLogHeader;
        private LegacyLeon.Controls.AeroButton btnOpenToolsFolder;
        private LegacyLeon.Controls.AeroButton btnCopyLog;
        private LegacyLeon.Controls.AeroButton btnClearLog;
        private System.Windows.Forms.RichTextBox rtbLog;
    }
}
