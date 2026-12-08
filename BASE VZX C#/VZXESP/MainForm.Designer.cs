#nullable enable
namespace VZXESP;

partial class MainForm
{
    private System.ComponentModel.IContainer? components;
    private Button connectButton = null!;
    private Button boxColorButton = null!;
    private Button lineColorButton = null!;
    private Button nameColorButton = null!;
    private Button skeletonColorButton = null!;
    private Button distanceColorButton = null!;
    private CheckBox boxCheck = null!;
    private CheckBox lineCheck = null!;
    private CheckBox nameCheck = null!;
    private CheckBox healthCheck = null!;
    private CheckBox skeletonCheck = null!;
    private CheckBox distanceCheck = null!;
    private CheckBox legitCheck = null!;
    private ComboBox aimRegionCombo = null!;
    private Label creditsLabel = null!;
    private LinkLabel discordLink = null!;
    private LinkLabel youTubeLink = null!;
    private Label profileLabel = null!;
    private Label statusLabel = null!;
    private Label aimRegionLabel = null!;

    private void InitializeComponent()
    {
        components = new System.ComponentModel.Container();
        connectButton = new Button();
        boxColorButton = new Button();
        lineColorButton = new Button();
        nameColorButton = new Button();
        skeletonColorButton = new Button();
        distanceColorButton = new Button();
        boxCheck = new CheckBox();
        lineCheck = new CheckBox();
        nameCheck = new CheckBox();
        healthCheck = new CheckBox();
        skeletonCheck = new CheckBox();
        distanceCheck = new CheckBox();
        legitCheck = new CheckBox();
        profileLabel = new Label();
        statusLabel = new Label();
        aimRegionLabel = new Label();
        aimRegionCombo = new ComboBox();
        creditsLabel = new Label();
        discordLink = new LinkLabel();
        youTubeLink = new LinkLabel();
        SuspendLayout();

        profileLabel.AutoSize = true;
        profileLabel.Location = new Point(16, 17);
        profileLabel.Name = "profileLabel";
        profileLabel.Text = "V8A / ARM64 · Free Fire 1.132.1";

        connectButton.Location = new Point(16, 48);
        connectButton.Name = "connectButton";
        connectButton.Size = new Size(352, 34);
        connectButton.Text = "Conectar ao BlueStacks";
        connectButton.Click += ConnectButton_Click;

        boxCheck.AutoSize = true;
        boxCheck.Location = new Point(20, 103);
        boxCheck.Name = "boxCheck";
        boxCheck.Text = "ESP Box";
        boxCheck.Checked = true;
        boxCheck.CheckedChanged += OptionsChanged;

        lineCheck.AutoSize = true;
        lineCheck.Location = new Point(200, 103);
        lineCheck.Name = "lineCheck";
        lineCheck.Text = "ESP Linha";
        lineCheck.Checked = true;
        lineCheck.CheckedChanged += OptionsChanged;

        nameCheck.AutoSize = true;
        nameCheck.Location = new Point(20, 137);
        nameCheck.Name = "nameCheck";
        nameCheck.Text = "ESP Name";
        nameCheck.Checked = true;
        nameCheck.CheckedChanged += OptionsChanged;

        healthCheck.AutoSize = true;
        healthCheck.Location = new Point(200, 137);
        healthCheck.Name = "healthCheck";
        healthCheck.Text = "ESP Health";
        healthCheck.Checked = true;
        healthCheck.CheckedChanged += OptionsChanged;

        skeletonCheck.AutoSize = true;
        skeletonCheck.Location = new Point(20, 171);
        skeletonCheck.Name = "skeletonCheck";
        skeletonCheck.Text = "ESP Skeleton";
        skeletonCheck.Checked = true;
        skeletonCheck.CheckedChanged += OptionsChanged;

        distanceCheck.AutoSize = true;
        distanceCheck.Location = new Point(200, 171);
        distanceCheck.Name = "distanceCheck";
        distanceCheck.Text = "ESP Distance";
        distanceCheck.Checked = true;
        distanceCheck.CheckedChanged += OptionsChanged;

        legitCheck.AutoSize = true;
        legitCheck.Location = new Point(20, 280);
        legitCheck.Name = "legitCheck";
        legitCheck.Text = "Aimbot Legit (troca de osso)";
        legitCheck.Enabled = false;
        legitCheck.CheckedChanged += OptionsChanged;

        boxColorButton.Location = new Point(16, 205);
        boxColorButton.Size = new Size(112, 28);
        boxColorButton.Name = "boxColorButton";
        boxColorButton.Text = "Box";
        boxColorButton.Tag = "Box";
        boxColorButton.Click += ColorButton_Click;

        lineColorButton.Location = new Point(136, 205);
        lineColorButton.Size = new Size(112, 28);
        lineColorButton.Name = "lineColorButton";
        lineColorButton.Text = "Linha";
        lineColorButton.Tag = "Linha";
        lineColorButton.Click += ColorButton_Click;

        nameColorButton.Location = new Point(256, 205);
        nameColorButton.Size = new Size(112, 28);
        nameColorButton.Name = "nameColorButton";
        nameColorButton.Text = "Name";
        nameColorButton.Tag = "Name";
        nameColorButton.Click += ColorButton_Click;

        skeletonColorButton.Location = new Point(16, 238);
        skeletonColorButton.Size = new Size(112, 28);
        skeletonColorButton.Name = "skeletonColorButton";
        skeletonColorButton.Text = "Skeleton";
        skeletonColorButton.Tag = "Skeleton";
        skeletonColorButton.Click += ColorButton_Click;

        distanceColorButton.Location = new Point(136, 238);
        distanceColorButton.Size = new Size(112, 28);
        distanceColorButton.Name = "distanceColorButton";
        distanceColorButton.Text = "Distance";
        distanceColorButton.Tag = "Distance";
        distanceColorButton.Click += ColorButton_Click;

        aimRegionLabel.AutoSize = true;
        aimRegionLabel.Location = new Point(20, 318);
        aimRegionLabel.Name = "aimRegionLabel";
        aimRegionLabel.Text = "Região do Aim:";
        aimRegionCombo.Location = new Point(130, 313);
        aimRegionCombo.Size = new Size(238, 25);
        aimRegionCombo.Name = "aimRegionCombo";
        aimRegionCombo.DropDownStyle = ComboBoxStyle.DropDownList;
        aimRegionCombo.Items.AddRange(new object[] { "Ombro esquerdo (original)", "Cabeça", "Pescoço", "Ombro direito" });
        aimRegionCombo.SelectedIndex = 0;
        aimRegionCombo.SelectedIndexChanged += OptionsChanged;

        statusLabel.Location = new Point(16, 350);
        statusLabel.Name = "statusLabel";
        statusLabel.Size = new Size(352, 62);
        statusLabel.Text = "Desconectado.";

        creditsLabel.Name = "creditsLabel";
        creditsLabel.Text = "VZX · Comunidade e conteúdo";
        creditsLabel.Location = new Point(16, 421);
        creditsLabel.Size = new Size(352, 18);
        creditsLabel.ForeColor = SystemColors.GrayText;
        discordLink.Name = "discordLink";
        discordLink.Text = "Discord · VZX";
        discordLink.Location = new Point(16, 446);
        discordLink.Size = new Size(150, 20);
        discordLink.LinkBehavior = LinkBehavior.HoverUnderline;
        discordLink.LinkClicked += DiscordLink_LinkClicked;
        youTubeLink.Name = "youTubeLink";
        youTubeLink.Text = "YouTube · @VzxCheats";
        youTubeLink.Location = new Point(184, 446);
        youTubeLink.Size = new Size(184, 20);
        youTubeLink.LinkBehavior = LinkBehavior.HoverUnderline;
        youTubeLink.LinkClicked += YouTubeLink_LinkClicked;
        Controls.Add(creditsLabel);
        Controls.Add(discordLink);
        Controls.Add(youTubeLink);

        AutoScaleDimensions = new SizeF(7, 15);
        AutoScaleMode = AutoScaleMode.Font;
        ClientSize = new Size(384, 480);
        Controls.Add(profileLabel);
        Controls.Add(connectButton);
        Controls.Add(boxCheck);
        Controls.Add(lineCheck);
        Controls.Add(nameCheck);
        Controls.Add(healthCheck);
        Controls.Add(skeletonCheck);
        Controls.Add(distanceCheck);
        Controls.Add(legitCheck);
        Controls.Add(boxColorButton);
        Controls.Add(lineColorButton);
        Controls.Add(nameColorButton);
        Controls.Add(skeletonColorButton);
        Controls.Add(distanceColorButton);
        Controls.Add(aimRegionLabel);
        Controls.Add(aimRegionCombo);
        Controls.Add(statusLabel);
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        Font = new Font("Segoe UI", 9F);
        StartPosition = FormStartPosition.CenterScreen;
        Name = "MainForm";
        Text = "BASE VZX C#";
        FormClosing += MainForm_FormClosing;
        ResumeLayout(false);
        PerformLayout();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && components != null)
        {
            components.Dispose();
        }

        base.Dispose(disposing);
    }
}
