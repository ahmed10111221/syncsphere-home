namespace WinFormsApp2
{
    partial class auth
    {
        /// <summary> 
        /// Required designer variable.
        /// </summary>
        private System.ComponentModel.IContainer components = null;

        /// <summary> 
        /// Clean up any resources being used.
        /// </summary>
        /// <param name="disposing">true if managed resources should be disposed; otherwise, false.</param>
        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        #region Component Designer generated code

        /// <summary> 
        /// Required method for Designer support - do not modify 
        /// the contents of this method with the code editor.
        /// </summary>
        private void InitializeComponent()
        {
            pnlAutomationHeader = new Panel();
            lblDescription = new Label();
            lblTitle = new Label();
            lblSection = new Label();
            btnSchedule = new Button();
            btnCreateRule = new Button();
            btnCreateRoutine = new Button();
            pnlMorning = new Panel();
            pnlMorningBottom = new Panel();
            btnplay1 = new Button();
            lblMorningTime = new Label();
            lblMorningStatus = new Label();
            lblMorning = new Label();
            lblMorningDesc = new Label();
            pnlSchedule = new Panel();
            lblScheduleTitle = new Label();
            pnlTriggers = new Panel();
            lblSavedTriggers = new Label();
            flpSavedTriggers = new FlowLayoutPanel();
            panel4 = new Panel();
            lblLightLevel = new Label();
            panel5 = new Panel();
            lblMotion = new Label();
            label7 = new Label();
            panel6 = new Panel();
            lblHumidity = new Label();
            panel8 = new Panel();
            lblTemperature = new Label();
            panel11 = new Panel();
            lblDoor = new Label();
            panel3 = new Panel();
            lblLocation = new Label();
            panel2 = new Panel();
            lblTime = new Label();
            lbltriggerddesc = new Label();
            lblTriggersTitle = new Label();
            pnlContent = new Panel();
            flpRoutines = new FlowLayoutPanel();
            pnlOverview = new Panel();
            label4 = new Label();
            overviewTitle = new Label();
            lblActivity = new Label();
            rulesPanel = new Panel();
            rulesTitle = new Label();
            txtSearch = new TextBox();
            tableHeader = new Label();
            ruleRows = new FlowLayoutPanel();
            rowMorning = new Panel();
            morningRule = new Label();
            morningTrigger = new Label();
            morningAction = new Label();
            btnToggleMorning = new Button();
            btnDeleteMorning = new Button();
            rowAway = new Panel();
            awayRule = new Label();
            awayTrigger = new Label();
            awayAction = new Label();
            btnToggleAway = new Button();
            btnDeleteAway = new Button();
            rowNight = new Panel();
            nightRule = new Label();
            nightTrigger = new Label();
            nightAction = new Label();
            btnToggleNight = new Button();
            btnDeleteNight = new Button();
            rowVacation = new Panel();
            vacationRule = new Label();
            vacationTrigger = new Label();
            vacationAction = new Label();
            btnToggleVacation = new Button();
            btnDeleteVacation = new Button();
            rowMotion = new Panel();
            motionRule = new Label();
            motionTrigger = new Label();
            motionAction = new Label();
            btnToggleMotion = new Button();
            btnDeleteMotion = new Button();
            pnlVacation = new Panel();
            pnlvacationBottom = new Panel();
            btnplay4 = new Button();
            lblvacatiomode = new Label();
            lblvacationStatus = new Label();
            lblVacation = new Label();
            lblVacationDesc = new Label();
            pnlNight = new Panel();
            pnlnightBottom = new Panel();
            btnplay3 = new Button();
            lblnightmode = new Label();
            lblnightStatus = new Label();
            lblNight = new Label();
            lblNightDesc = new Label();
            pnlAway = new Panel();
            pnlawayBottom = new Panel();
            btnplay2 = new Button();
            lblawaymode = new Label();
            lblawayStatus = new Label();
            lblAway = new Label();
            lblAwayDesc = new Label();
            pnlAutomationHeader.SuspendLayout();
            pnlMorning.SuspendLayout();
            pnlMorningBottom.SuspendLayout();
            pnlSchedule.SuspendLayout();
            pnlTriggers.SuspendLayout();
            panel4.SuspendLayout();
            panel5.SuspendLayout();
            panel6.SuspendLayout();
            panel8.SuspendLayout();
            panel11.SuspendLayout();
            panel3.SuspendLayout();
            panel2.SuspendLayout();
            pnlContent.SuspendLayout();
            pnlOverview.SuspendLayout();
            rulesPanel.SuspendLayout();
            ruleRows.SuspendLayout();
            rowMorning.SuspendLayout();
            rowAway.SuspendLayout();
            rowNight.SuspendLayout();
            rowVacation.SuspendLayout();
            rowMotion.SuspendLayout();
            pnlVacation.SuspendLayout();
            pnlvacationBottom.SuspendLayout();
            pnlNight.SuspendLayout();
            pnlnightBottom.SuspendLayout();
            pnlAway.SuspendLayout();
            pnlawayBottom.SuspendLayout();
            SuspendLayout();
            // 
            // pnlAutomationHeader
            // 
            pnlAutomationHeader.Controls.Add(lblDescription);
            pnlAutomationHeader.Controls.Add(lblTitle);
            pnlAutomationHeader.Controls.Add(lblSection);
            pnlAutomationHeader.Controls.Add(btnSchedule);
            pnlAutomationHeader.Controls.Add(btnCreateRule);
            pnlAutomationHeader.Controls.Add(btnCreateRoutine);
            pnlAutomationHeader.Dock = DockStyle.Top;
            pnlAutomationHeader.Location = new Point(0, 0);
            pnlAutomationHeader.Name = "pnlAutomationHeader";
            pnlAutomationHeader.Size = new Size(1603, 97);
            pnlAutomationHeader.TabIndex = 0;
            // 
            // lblDescription
            // 
            lblDescription.AutoSize = true;
            lblDescription.ForeColor = Color.FromArgb(170, 175, 205);
            lblDescription.Location = new Point(74, 76);
            lblDescription.Name = "lblDescription";
            lblDescription.Size = new Size(484, 20);
            lblDescription.TabIndex = 5;
            lblDescription.Text = "Create, manage, and schedule automations to make your home smarter.";
            // 
            // lblTitle
            // 
            lblTitle.AutoSize = true;
            lblTitle.Font = new Font("Segoe UI", 18F, FontStyle.Bold, GraphicsUnit.Point, 0);
            lblTitle.ForeColor = Color.White;
            lblTitle.Location = new Point(68, 35);
            lblTitle.Name = "lblTitle";
            lblTitle.Size = new Size(347, 41);
            lblTitle.TabIndex = 4;
            lblTitle.Text = "Routines & Schedules ⚡";
            // 
            // lblSection
            // 
            lblSection.AutoSize = true;
            lblSection.BackColor = Color.FromArgb(10, 15, 38);
            lblSection.FlatStyle = FlatStyle.Flat;
            lblSection.Font = new Font("Segoe UI", 10.8F, FontStyle.Bold, GraphicsUnit.Point, 0);
            lblSection.ForeColor = Color.FromArgb(185, 164, 248);
            lblSection.Location = new Point(68, 13);
            lblSection.Name = "lblSection";
            lblSection.Size = new Size(114, 25);
            lblSection.TabIndex = 3;
            lblSection.Text = "Automation";
            // 
            // btnSchedule
            // 
            btnSchedule.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnSchedule.BackColor = Color.FromArgb(45, 51, 93);
            btnSchedule.Cursor = Cursors.Hand;
            btnSchedule.FlatAppearance.BorderSize = 0;
            btnSchedule.FlatStyle = FlatStyle.Flat;
            btnSchedule.ForeColor = Color.White;
            btnSchedule.Location = new Point(1125, 35);
            btnSchedule.Name = "btnSchedule";
            btnSchedule.Size = new Size(110, 35);
            btnSchedule.TabIndex = 2;
            btnSchedule.Text = "▦ Schedule";
            btnSchedule.UseVisualStyleBackColor = false;
            btnSchedule.Click += btnSchedule_Click;
            // 
            // btnCreateRule
            // 
            btnCreateRule.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnCreateRule.Cursor = Cursors.Hand;
            btnCreateRule.FlatAppearance.BorderSize = 0;
            btnCreateRule.FlatStyle = FlatStyle.Flat;
            btnCreateRule.ForeColor = Color.White;
            btnCreateRule.Location = new Point(995, 35);
            btnCreateRule.Name = "btnCreateRule";
            btnCreateRule.Size = new Size(125, 35);
            btnCreateRule.TabIndex = 1;
            btnCreateRule.Text = "⚡ Create Rule";
            btnCreateRule.UseVisualStyleBackColor = true;
            btnCreateRule.Click += btnCreateRule_Click;
            // 
            // btnCreateRoutine
            // 
            btnCreateRoutine.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnCreateRoutine.BackColor = Color.FromArgb(105, 67, 216);
            btnCreateRoutine.Cursor = Cursors.Hand;
            btnCreateRoutine.FlatAppearance.BorderSize = 0;
            btnCreateRoutine.FlatStyle = FlatStyle.Flat;
            btnCreateRoutine.Font = new Font("Segoe UI", 9F, FontStyle.Bold, GraphicsUnit.Point, 0);
            btnCreateRoutine.ForeColor = Color.White;
            btnCreateRoutine.Location = new Point(833, 35);
            btnCreateRoutine.Name = "btnCreateRoutine";
            btnCreateRoutine.Size = new Size(152, 35);
            btnCreateRoutine.TabIndex = 0;
            btnCreateRoutine.Text = "+ Create Routine";
            btnCreateRoutine.UseVisualStyleBackColor = false;
            btnCreateRoutine.Click += btnCreateRoutine_Click_1;
            // 
            // pnlMorning
            // 
            pnlMorning.BackColor = Color.Transparent;
            pnlMorning.BackgroundImage = Properties.Resources.Screenshot_2026_11_03_013753;
            pnlMorning.BackgroundImageLayout = ImageLayout.Stretch;
            pnlMorning.Controls.Add(pnlMorningBottom);
            pnlMorning.Controls.Add(lblMorningStatus);
            pnlMorning.Controls.Add(lblMorning);
            pnlMorning.Controls.Add(lblMorningDesc);
            pnlMorning.Location = new Point(83, 117);
            pnlMorning.Name = "pnlMorning";
            pnlMorning.Size = new Size(307, 228);
            pnlMorning.TabIndex = 1;
            // 
            // pnlMorningBottom
            // 
            pnlMorningBottom.BackColor = Color.DarkSlateBlue;
            pnlMorningBottom.Controls.Add(btnplay1);
            pnlMorningBottom.Controls.Add(lblMorningTime);
            pnlMorningBottom.Location = new Point(10, 173);
            pnlMorningBottom.Name = "pnlMorningBottom";
            pnlMorningBottom.Size = new Size(235, 36);
            pnlMorningBottom.TabIndex = 4;
            // 
            // btnplay1
            // 
            btnplay1.AccessibleDescription = "b";
            btnplay1.BackColor = Color.FromArgb(65, 57, 120);
            btnplay1.FlatAppearance.BorderSize = 0;
            btnplay1.FlatStyle = FlatStyle.Flat;
            btnplay1.ForeColor = Color.White;
            btnplay1.Location = new Point(203, 0);
            btnplay1.Name = "btnplay1";
            btnplay1.Size = new Size(29, 33);
            btnplay1.TabIndex = 1;
            btnplay1.Text = "▶";
            btnplay1.UseVisualStyleBackColor = false;
            btnplay1.Click += btnplay1_Click_3;
            // 
            // lblMorningTime
            // 
            lblMorningTime.AutoSize = true;
            lblMorningTime.BackColor = Color.Transparent;
            lblMorningTime.Font = new Font("Segoe UI", 7F);
            lblMorningTime.ForeColor = Color.White;
            lblMorningTime.Location = new Point(3, 10);
            lblMorningTime.Name = "lblMorningTime";
            lblMorningTime.Size = new Size(129, 15);
            lblMorningTime.TabIndex = 0;
            lblMorningTime.Text = "◷ 07:00 AM (Mon - Fri)";
            // 
            // lblMorningStatus
            // 
            lblMorningStatus.AutoSize = true;
            lblMorningStatus.Font = new Font("Segoe UI", 9F, FontStyle.Bold, GraphicsUnit.Point, 0);
            lblMorningStatus.ForeColor = Color.LimeGreen;
            lblMorningStatus.Location = new Point(255, 12);
            lblMorningStatus.Name = "lblMorningStatus";
            lblMorningStatus.Size = new Size(42, 20);
            lblMorningStatus.TabIndex = 3;
            lblMorningStatus.Text = "● On";
            // 
            // lblMorning
            // 
            lblMorning.AutoSize = true;
            lblMorning.BackColor = Color.Transparent;
            lblMorning.Font = new Font("Segoe UI", 10.8F, FontStyle.Bold, GraphicsUnit.Point, 0);
            lblMorning.ForeColor = Color.FromArgb(10, 15, 38);
            lblMorning.Location = new Point(10, 120);
            lblMorning.Name = "lblMorning";
            lblMorning.Size = new Size(157, 25);
            lblMorning.TabIndex = 1;
            lblMorning.Text = "Morning Routine";
            // 
            // lblMorningDesc
            // 
            lblMorningDesc.AutoSize = true;
            lblMorningDesc.BackColor = Color.Transparent;
            lblMorningDesc.Font = new Font("Segoe UI", 7.8F, FontStyle.Regular, GraphicsUnit.Point, 0);
            lblMorningDesc.ForeColor = Color.MidnightBlue;
            lblMorningDesc.Location = new Point(10, 145);
            lblMorningDesc.Name = "lblMorningDesc";
            lblMorningDesc.Size = new Size(170, 17);
            lblMorningDesc.TabIndex = 2;
            lblMorningDesc.Text = "Start your day automatically";
            // 
            // pnlSchedule
            // 
            pnlSchedule.BackColor = Color.FromArgb(22, 29, 63);
            pnlSchedule.Controls.Add(lblScheduleTitle);
            pnlSchedule.Location = new Point(83, 362);
            pnlSchedule.Name = "pnlSchedule";
            pnlSchedule.Size = new Size(956, 265);
            pnlSchedule.TabIndex = 5;
            // 
            // lblScheduleTitle
            // 
            lblScheduleTitle.AutoSize = true;
            lblScheduleTitle.BackColor = Color.Transparent;
            lblScheduleTitle.Font = new Font("Segoe UI", 12F, FontStyle.Bold, GraphicsUnit.Point, 0);
            lblScheduleTitle.ForeColor = Color.White;
            lblScheduleTitle.Location = new Point(15, 12);
            lblScheduleTitle.Name = "lblScheduleTitle";
            lblScheduleTitle.Size = new Size(292, 28);
            lblScheduleTitle.TabIndex = 0;
            lblScheduleTitle.Text = "Today's Automation Schedule";
            // 
            // pnlTriggers
            // 
            pnlTriggers.AutoScroll = true;
            pnlTriggers.BackColor = Color.FromArgb(22, 29, 63);
            pnlTriggers.Controls.Add(lblSavedTriggers);
            pnlTriggers.Controls.Add(flpSavedTriggers);
            pnlTriggers.Controls.Add(panel4);
            pnlTriggers.Controls.Add(panel5);
            pnlTriggers.Controls.Add(panel6);
            pnlTriggers.Controls.Add(panel8);
            pnlTriggers.Controls.Add(panel11);
            pnlTriggers.Controls.Add(panel3);
            pnlTriggers.Controls.Add(panel2);
            pnlTriggers.Controls.Add(lbltriggerddesc);
            pnlTriggers.Controls.Add(lblTriggersTitle);
            pnlTriggers.Location = new Point(1079, 355);
            pnlTriggers.Name = "pnlTriggers";
            pnlTriggers.Size = new Size(457, 260);
            pnlTriggers.TabIndex = 8;
            // 
            // lblSavedTriggers
            // 
            lblSavedTriggers.AutoSize = true;
            lblSavedTriggers.Font = new Font("Segoe UI", 12F, FontStyle.Bold, GraphicsUnit.Point, 0);
            lblSavedTriggers.ForeColor = Color.White;
            lblSavedTriggers.Location = new Point(12, 234);
            lblSavedTriggers.Name = "lblSavedTriggers";
            lblSavedTriggers.Size = new Size(150, 28);
            lblSavedTriggers.TabIndex = 16;
            lblSavedTriggers.Text = "Saved Triggers";
            // 
            // flpSavedTriggers
            // 
            flpSavedTriggers.AutoSize = true;
            flpSavedTriggers.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            flpSavedTriggers.FlowDirection = FlowDirection.TopDown;
            flpSavedTriggers.Location = new Point(233, 249);
            flpSavedTriggers.Name = "flpSavedTriggers";
            flpSavedTriggers.Size = new Size(0, 0);
            flpSavedTriggers.TabIndex = 15;
            flpSavedTriggers.WrapContents = false;
            // 
            // panel4
            // 
            panel4.BackColor = Color.FromArgb(40, 47, 92);
            panel4.Controls.Add(lblLightLevel);
            panel4.Location = new Point(233, 155);
            panel4.Name = "panel4";
            panel4.Size = new Size(111, 73);
            panel4.TabIndex = 4;
            panel4.Tag = "Light Level";
            panel4.Click += OpenTrigger_Click;
            // 
            // lblLightLevel
            // 
            lblLightLevel.AutoSize = true;
            lblLightLevel.Font = new Font("Segoe UI", 9F, FontStyle.Bold, GraphicsUnit.Point, 0);
            lblLightLevel.ForeColor = Color.White;
            lblLightLevel.Location = new Point(14, 27);
            lblLightLevel.Name = "lblLightLevel";
            lblLightLevel.Size = new Size(85, 20);
            lblLightLevel.TabIndex = 0;
            lblLightLevel.Text = "Light Level";
            lblLightLevel.TextAlign = ContentAlignment.MiddleCenter;
            // 
            // panel5
            // 
            panel5.BackColor = Color.FromArgb(40, 47, 92);
            panel5.Controls.Add(lblMotion);
            panel5.Controls.Add(label7);
            panel5.Location = new Point(211, 67);
            panel5.Name = "panel5";
            panel5.Size = new Size(85, 73);
            panel5.TabIndex = 4;
            panel5.Tag = "Motion";
            panel5.Click += OpenTrigger_Click;
            // 
            // lblMotion
            // 
            lblMotion.AutoSize = true;
            lblMotion.Font = new Font("Segoe UI", 9F, FontStyle.Bold, GraphicsUnit.Point, 0);
            lblMotion.ForeColor = Color.White;
            lblMotion.Location = new Point(12, 26);
            lblMotion.Name = "lblMotion";
            lblMotion.Size = new Size(60, 20);
            lblMotion.TabIndex = 1;
            lblMotion.Text = "Motion";
            lblMotion.TextAlign = ContentAlignment.MiddleCenter;
            // 
            // label7
            // 
            label7.AutoSize = true;
            label7.Location = new Point(118, 110);
            label7.Name = "label7";
            label7.Size = new Size(50, 20);
            label7.TabIndex = 0;
            label7.Text = "label7";
            // 
            // panel6
            // 
            panel6.BackColor = Color.FromArgb(40, 47, 92);
            panel6.Controls.Add(lblHumidity);
            panel6.Location = new Point(136, 155);
            panel6.Name = "panel6";
            panel6.Size = new Size(85, 73);
            panel6.TabIndex = 4;
            panel6.Tag = "Humidity";
            panel6.Click += OpenTrigger_Click;
            // 
            // lblHumidity
            // 
            lblHumidity.AutoSize = true;
            lblHumidity.BackColor = Color.Transparent;
            lblHumidity.Font = new Font("Segoe UI", 9F, FontStyle.Bold, GraphicsUnit.Point, 0);
            lblHumidity.ForeColor = Color.White;
            lblHumidity.Location = new Point(9, 26);
            lblHumidity.Name = "lblHumidity";
            lblHumidity.Size = new Size(74, 20);
            lblHumidity.TabIndex = 0;
            lblHumidity.Text = "Humidity";
            lblHumidity.TextAlign = ContentAlignment.MiddleCenter;
            // 
            // panel8
            // 
            panel8.BackColor = Color.FromArgb(40, 47, 92);
            panel8.Controls.Add(lblTemperature);
            panel8.Location = new Point(14, 155);
            panel8.Name = "panel8";
            panel8.Size = new Size(110, 73);
            panel8.TabIndex = 4;
            panel8.Tag = "Temperature";
            panel8.Click += OpenTrigger_Click;
            // 
            // lblTemperature
            // 
            lblTemperature.AutoSize = true;
            lblTemperature.Font = new Font("Segoe UI", 7.8F, FontStyle.Bold, GraphicsUnit.Point, 0);
            lblTemperature.ForeColor = Color.White;
            lblTemperature.Location = new Point(16, 29);
            lblTemperature.Name = "lblTemperature";
            lblTemperature.Size = new Size(86, 17);
            lblTemperature.TabIndex = 0;
            lblTemperature.Text = "Temperature";
            lblTemperature.TextAlign = ContentAlignment.MiddleCenter;
            // 
            // panel11
            // 
            panel11.BackColor = Color.FromArgb(40, 47, 92);
            panel11.Controls.Add(lblDoor);
            panel11.Location = new Point(312, 67);
            panel11.Name = "panel11";
            panel11.Size = new Size(85, 73);
            panel11.TabIndex = 4;
            panel11.Tag = "Door";
            panel11.Click += OpenTrigger_Click;
            // 
            // lblDoor
            // 
            lblDoor.AutoSize = true;
            lblDoor.Font = new Font("Segoe UI", 9F, FontStyle.Bold, GraphicsUnit.Point, 0);
            lblDoor.ForeColor = Color.White;
            lblDoor.Location = new Point(18, 23);
            lblDoor.Name = "lblDoor";
            lblDoor.Size = new Size(44, 20);
            lblDoor.TabIndex = 0;
            lblDoor.Text = "Door";
            lblDoor.TextAlign = ContentAlignment.MiddleCenter;
            // 
            // panel3
            // 
            panel3.BackColor = Color.FromArgb(40, 47, 92);
            panel3.Controls.Add(lblLocation);
            panel3.Location = new Point(110, 67);
            panel3.Name = "panel3";
            panel3.Size = new Size(85, 73);
            panel3.TabIndex = 4;
            panel3.Tag = "Location";
            panel3.Click += OpenTrigger_Click;
            // 
            // lblLocation
            // 
            lblLocation.AutoSize = true;
            lblLocation.Font = new Font("Segoe UI", 9F, FontStyle.Bold, GraphicsUnit.Point, 0);
            lblLocation.ForeColor = Color.White;
            lblLocation.Location = new Point(10, 26);
            lblLocation.Name = "lblLocation";
            lblLocation.Size = new Size(69, 20);
            lblLocation.TabIndex = 0;
            lblLocation.Text = "Location";
            lblLocation.TextAlign = ContentAlignment.MiddleCenter;
            // 
            // panel2
            // 
            panel2.BackColor = Color.FromArgb(40, 47, 92);
            panel2.Controls.Add(lblTime);
            panel2.Location = new Point(9, 67);
            panel2.Name = "panel2";
            panel2.Size = new Size(85, 73);
            panel2.TabIndex = 3;
            panel2.Tag = "Time";
            panel2.Click += OpenTrigger_Click;
            // 
            // lblTime
            // 
            lblTime.AutoSize = true;
            lblTime.Font = new Font("Segoe UI", 9F, FontStyle.Bold, GraphicsUnit.Point, 0);
            lblTime.ForeColor = Color.White;
            lblTime.Location = new Point(21, 26);
            lblTime.Name = "lblTime";
            lblTime.Size = new Size(44, 20);
            lblTime.TabIndex = 0;
            lblTime.Text = "Time";
            lblTime.TextAlign = ContentAlignment.MiddleCenter;
            // 
            // lbltriggerddesc
            // 
            lbltriggerddesc.AutoSize = true;
            lbltriggerddesc.Font = new Font("Segoe UI", 7.8F, FontStyle.Regular, GraphicsUnit.Point, 0);
            lbltriggerddesc.ForeColor = Color.LightGray;
            lbltriggerddesc.Location = new Point(12, 35);
            lbltriggerddesc.Name = "lbltriggerddesc";
            lbltriggerddesc.Size = new Size(198, 17);
            lbltriggerddesc.TabIndex = 2;
            lbltriggerddesc.Text = "Automation can be triggered by:";
            // 
            // lblTriggersTitle
            // 
            lblTriggersTitle.AutoSize = true;
            lblTriggersTitle.Font = new Font("Segoe UI", 12F, FontStyle.Bold, GraphicsUnit.Point, 0);
            lblTriggersTitle.ForeColor = Color.White;
            lblTriggersTitle.Location = new Point(14, 7);
            lblTriggersTitle.Name = "lblTriggersTitle";
            lblTriggersTitle.Size = new Size(186, 28);
            lblTriggersTitle.TabIndex = 0;
            lblTriggersTitle.Text = "Trigger Conditions";
            // 
            // pnlContent
            // 
            pnlContent.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            pnlContent.AutoScroll = true;
            pnlContent.CausesValidation = false;
            pnlContent.Controls.Add(flpRoutines);
            pnlContent.Controls.Add(pnlOverview);
            pnlContent.Controls.Add(rulesPanel);
            pnlContent.Controls.Add(pnlVacation);
            pnlContent.Controls.Add(pnlNight);
            pnlContent.Controls.Add(pnlAway);
            pnlContent.Controls.Add(pnlAutomationHeader);
            pnlContent.Controls.Add(pnlMorning);
            pnlContent.Controls.Add(pnlSchedule);
            pnlContent.Controls.Add(pnlTriggers);
            pnlContent.Location = new Point(-25, 0);
            pnlContent.Name = "pnlContent";
            pnlContent.Size = new Size(1603, 1056);
            pnlContent.TabIndex = 10;
            // 
            // flpRoutines
            // 
            flpRoutines.AutoScroll = true;
            flpRoutines.Location = new Point(83, 117);
            flpRoutines.Name = "flpRoutines";
            flpRoutines.Size = new Size(1380, 242);
            flpRoutines.TabIndex = 14;
            flpRoutines.WrapContents = false;
            // 
            // pnlOverview
            // 
            pnlOverview.BackColor = Color.FromArgb(22, 29, 63);
            pnlOverview.Controls.Add(label4);
            pnlOverview.Controls.Add(overviewTitle);
            pnlOverview.Controls.Add(lblActivity);
            pnlOverview.Location = new Point(1183, 661);
            pnlOverview.Name = "pnlOverview";
            pnlOverview.Size = new Size(353, 306);
            pnlOverview.TabIndex = 13;
            // 
            // label4
            // 
            label4.Font = new Font("Segoe UI", 14F, FontStyle.Bold);
            label4.ForeColor = Color.White;
            label4.Location = new Point(200, 79);
            label4.Name = "label4";
            label4.Size = new Size(153, 125);
            label4.TabIndex = 3;
            // 
            // overviewTitle
            // 
            overviewTitle.Font = new Font("Segoe UI", 16F, FontStyle.Bold);
            overviewTitle.ForeColor = Color.White;
            overviewTitle.Location = new Point(20, 15);
            overviewTitle.Name = "overviewTitle";
            overviewTitle.Size = new Size(313, 38);
            overviewTitle.TabIndex = 0;
            overviewTitle.Text = "Automation Overview";
            // 
            // lblActivity
            // 
            lblActivity.ForeColor = Color.LightGray;
            lblActivity.Location = new Point(20, 257);
            lblActivity.Name = "lblActivity";
            lblActivity.Size = new Size(1020, 25);
            lblActivity.TabIndex = 2;
            lblActivity.Text = "Recent Activity: Dashboard ready";
            // 
            // rulesPanel
            // 
            rulesPanel.BackColor = Color.FromArgb(22, 29, 63);
            rulesPanel.Controls.Add(rulesTitle);
            rulesPanel.Controls.Add(txtSearch);
            rulesPanel.Controls.Add(tableHeader);
            rulesPanel.Controls.Add(ruleRows);
            rulesPanel.Location = new Point(82, 642);
            rulesPanel.Name = "rulesPanel";
            rulesPanel.Size = new Size(1085, 365);
            rulesPanel.TabIndex = 12;
            // 
            // rulesTitle
            // 
            rulesTitle.Font = new Font("Segoe UI", 16F, FontStyle.Bold);
            rulesTitle.ForeColor = Color.White;
            rulesTitle.Location = new Point(20, 15);
            rulesTitle.Name = "rulesTitle";
            rulesTitle.Size = new Size(650, 36);
            rulesTitle.TabIndex = 0;
            rulesTitle.Text = "Automation Rules (If This Then That)";
            // 
            // txtSearch
            // 
            txtSearch.BackColor = Color.FromArgb(38, 45, 87);
            txtSearch.BorderStyle = BorderStyle.FixedSingle;
            txtSearch.ForeColor = Color.White;
            txtSearch.Location = new Point(765, 20);
            txtSearch.Name = "txtSearch";
            txtSearch.PlaceholderText = "Search automations...";
            txtSearch.Size = new Size(300, 27);
            txtSearch.TabIndex = 1;
            // 
            // tableHeader
            // 
            tableHeader.ForeColor = Color.LightGray;
            tableHeader.Location = new Point(18, 65);
            tableHeader.Name = "tableHeader";
            tableHeader.Size = new Size(980, 28);
            tableHeader.TabIndex = 2;
            tableHeader.Text = "Automation / Rule                 Trigger (IF)                      Action (THEN)";
            // 
            // ruleRows
            // 
            ruleRows.AutoScroll = true;
            ruleRows.BackColor = Color.FromArgb(22, 29, 63);
            ruleRows.Controls.Add(rowMorning);
            ruleRows.Controls.Add(rowAway);
            ruleRows.Controls.Add(rowNight);
            ruleRows.Controls.Add(rowVacation);
            ruleRows.Controls.Add(rowMotion);
            ruleRows.FlowDirection = FlowDirection.TopDown;
            ruleRows.Location = new Point(15, 100);
            ruleRows.Name = "ruleRows";
            ruleRows.Size = new Size(1050, 250);
            ruleRows.TabIndex = 3;
            ruleRows.WrapContents = false;
            // 
            // rowMorning
            // 
            rowMorning.BackColor = Color.FromArgb(34, 42, 82);
            rowMorning.Controls.Add(morningRule);
            rowMorning.Controls.Add(morningTrigger);
            rowMorning.Controls.Add(morningAction);
            rowMorning.Controls.Add(btnToggleMorning);
            rowMorning.Controls.Add(btnDeleteMorning);
            rowMorning.Location = new Point(0, 0);
            rowMorning.Margin = new Padding(0, 0, 0, 4);
            rowMorning.Name = "rowMorning";
            rowMorning.Size = new Size(1040, 44);
            rowMorning.TabIndex = 0;
            // 
            // morningRule
            // 
            morningRule.ForeColor = Color.White;
            morningRule.Location = new Point(10, 12);
            morningRule.Name = "morningRule";
            morningRule.Size = new Size(220, 25);
            morningRule.TabIndex = 0;
            morningRule.Text = "Morning Routine";
            // 
            // morningTrigger
            // 
            morningTrigger.ForeColor = Color.White;
            morningTrigger.Location = new Point(240, 12);
            morningTrigger.Name = "morningTrigger";
            morningTrigger.Size = new Size(230, 25);
            morningTrigger.TabIndex = 1;
            morningTrigger.Text = "07:00 AM (Mon - Fri)";
            // 
            // morningAction
            // 
            morningAction.ForeColor = Color.White;
            morningAction.Location = new Point(485, 12);
            morningAction.Name = "morningAction";
            morningAction.Size = new Size(315, 25);
            morningAction.TabIndex = 2;
            morningAction.Text = "Lights 70%, AC 24°C";
            // 
            // btnToggleMorning
            // 
            btnToggleMorning.BackColor = Color.FromArgb(115, 68, 230);
            btnToggleMorning.ForeColor = Color.White;
            btnToggleMorning.Location = new Point(812, 6);
            btnToggleMorning.Name = "btnToggleMorning";
            btnToggleMorning.Size = new Size(90, 32);
            btnToggleMorning.TabIndex = 3;
            btnToggleMorning.Text = "ON";
            btnToggleMorning.UseVisualStyleBackColor = false;
            btnToggleMorning.Click += btnMorningToggle_Click;
            // 
            // btnDeleteMorning
            // 
            btnDeleteMorning.BackColor = Color.FromArgb(165, 45, 75);
            btnDeleteMorning.ForeColor = Color.White;
            btnDeleteMorning.Location = new Point(912, 6);
            btnDeleteMorning.Name = "btnDeleteMorning";
            btnDeleteMorning.Size = new Size(105, 32);
            btnDeleteMorning.TabIndex = 4;
            btnDeleteMorning.Text = "Delete";
            btnDeleteMorning.UseVisualStyleBackColor = false;
            btnDeleteMorning.Click += btnDeleteRule_Click;
            // 
            // rowAway
            // 
            rowAway.BackColor = Color.FromArgb(34, 42, 82);
            rowAway.Controls.Add(awayRule);
            rowAway.Controls.Add(awayTrigger);
            rowAway.Controls.Add(awayAction);
            rowAway.Controls.Add(btnToggleAway);
            rowAway.Controls.Add(btnDeleteAway);
            rowAway.Location = new Point(0, 48);
            rowAway.Margin = new Padding(0, 0, 0, 4);
            rowAway.Name = "rowAway";
            rowAway.Size = new Size(1040, 44);
            rowAway.TabIndex = 1;
            // 
            // awayRule
            // 
            awayRule.ForeColor = Color.White;
            awayRule.Location = new Point(10, 12);
            awayRule.Name = "awayRule";
            awayRule.Size = new Size(220, 25);
            awayRule.TabIndex = 0;
            awayRule.Text = "Away Mode";
            // 
            // awayTrigger
            // 
            awayTrigger.ForeColor = Color.White;
            awayTrigger.Location = new Point(240, 12);
            awayTrigger.Name = "awayTrigger";
            awayTrigger.Size = new Size(230, 25);
            awayTrigger.TabIndex = 1;
            awayTrigger.Text = "Nobody is home";
            // 
            // awayAction
            // 
            awayAction.ForeColor = Color.White;
            awayAction.Location = new Point(485, 12);
            awayAction.Name = "awayAction";
            awayAction.Size = new Size(315, 25);
            awayAction.TabIndex = 2;
            awayAction.Text = "Lights off, security armed";
            // 
            // btnToggleAway
            // 
            btnToggleAway.BackColor = Color.FromArgb(115, 68, 230);
            btnToggleAway.ForeColor = Color.White;
            btnToggleAway.Location = new Point(812, 6);
            btnToggleAway.Name = "btnToggleAway";
            btnToggleAway.Size = new Size(90, 32);
            btnToggleAway.TabIndex = 3;
            btnToggleAway.Text = "ON";
            btnToggleAway.UseVisualStyleBackColor = false;
            btnToggleAway.Click += btnMorningToggle_Click;
            // 
            // btnDeleteAway
            // 
            btnDeleteAway.BackColor = Color.FromArgb(165, 45, 75);
            btnDeleteAway.ForeColor = Color.White;
            btnDeleteAway.Location = new Point(912, 6);
            btnDeleteAway.Name = "btnDeleteAway";
            btnDeleteAway.Size = new Size(105, 32);
            btnDeleteAway.TabIndex = 4;
            btnDeleteAway.Text = "Delete";
            btnDeleteAway.UseVisualStyleBackColor = false;
            btnDeleteAway.Click += btnDeleteRule_Click;
            // 
            // rowNight
            // 
            rowNight.BackColor = Color.FromArgb(34, 42, 82);
            rowNight.Controls.Add(nightRule);
            rowNight.Controls.Add(nightTrigger);
            rowNight.Controls.Add(nightAction);
            rowNight.Controls.Add(btnToggleNight);
            rowNight.Controls.Add(btnDeleteNight);
            rowNight.Location = new Point(0, 96);
            rowNight.Margin = new Padding(0, 0, 0, 4);
            rowNight.Name = "rowNight";
            rowNight.Size = new Size(1040, 44);
            rowNight.TabIndex = 2;
            // 
            // nightRule
            // 
            nightRule.ForeColor = Color.White;
            nightRule.Location = new Point(10, 12);
            nightRule.Name = "nightRule";
            nightRule.Size = new Size(220, 25);
            nightRule.TabIndex = 0;
            nightRule.Text = "Night Mode";
            // 
            // nightTrigger
            // 
            nightTrigger.ForeColor = Color.White;
            nightTrigger.Location = new Point(240, 12);
            nightTrigger.Name = "nightTrigger";
            nightTrigger.Size = new Size(230, 25);
            nightTrigger.TabIndex = 1;
            nightTrigger.Text = "11:00 PM (Daily)";
            // 
            // nightAction
            // 
            nightAction.ForeColor = Color.White;
            nightAction.Location = new Point(485, 12);
            nightAction.Name = "nightAction";
            nightAction.Size = new Size(315, 25);
            nightAction.TabIndex = 2;
            nightAction.Text = "Dim lights, lock doors";
            // 
            // btnToggleNight
            // 
            btnToggleNight.BackColor = Color.FromArgb(115, 68, 230);
            btnToggleNight.ForeColor = Color.White;
            btnToggleNight.Location = new Point(812, 6);
            btnToggleNight.Name = "btnToggleNight";
            btnToggleNight.Size = new Size(90, 32);
            btnToggleNight.TabIndex = 3;
            btnToggleNight.Text = "ON";
            btnToggleNight.UseVisualStyleBackColor = false;
            btnToggleNight.Click += btnMorningToggle_Click;
            // 
            // btnDeleteNight
            // 
            btnDeleteNight.BackColor = Color.FromArgb(165, 45, 75);
            btnDeleteNight.ForeColor = Color.White;
            btnDeleteNight.Location = new Point(912, 6);
            btnDeleteNight.Name = "btnDeleteNight";
            btnDeleteNight.Size = new Size(105, 32);
            btnDeleteNight.TabIndex = 4;
            btnDeleteNight.Text = "Delete";
            btnDeleteNight.UseVisualStyleBackColor = false;
            btnDeleteNight.Click += btnDeleteRule_Click;
            // 
            // rowVacation
            // 
            rowVacation.BackColor = Color.FromArgb(34, 42, 82);
            rowVacation.Controls.Add(vacationRule);
            rowVacation.Controls.Add(vacationTrigger);
            rowVacation.Controls.Add(vacationAction);
            rowVacation.Controls.Add(btnToggleVacation);
            rowVacation.Controls.Add(btnDeleteVacation);
            rowVacation.Location = new Point(0, 144);
            rowVacation.Margin = new Padding(0, 0, 0, 4);
            rowVacation.Name = "rowVacation";
            rowVacation.Size = new Size(1040, 44);
            rowVacation.TabIndex = 3;
            // 
            // vacationRule
            // 
            vacationRule.ForeColor = Color.White;
            vacationRule.Location = new Point(10, 12);
            vacationRule.Name = "vacationRule";
            vacationRule.Size = new Size(220, 25);
            vacationRule.TabIndex = 0;
            vacationRule.Text = "Vacation Mode";
            // 
            // vacationTrigger
            // 
            vacationTrigger.ForeColor = Color.White;
            vacationTrigger.Location = new Point(240, 12);
            vacationTrigger.Name = "vacationTrigger";
            vacationTrigger.Size = new Size(230, 25);
            vacationTrigger.TabIndex = 1;
            vacationTrigger.Text = "Nov 20 - Nov 27";
            // 
            // vacationAction
            // 
            vacationAction.ForeColor = Color.White;
            vacationAction.Location = new Point(485, 12);
            vacationAction.Name = "vacationAction";
            vacationAction.Size = new Size(315, 25);
            vacationAction.TabIndex = 2;
            vacationAction.Text = "Security and cameras on";
            // 
            // btnToggleVacation
            // 
            btnToggleVacation.BackColor = Color.FromArgb(115, 68, 230);
            btnToggleVacation.ForeColor = Color.White;
            btnToggleVacation.Location = new Point(812, 6);
            btnToggleVacation.Name = "btnToggleVacation";
            btnToggleVacation.Size = new Size(90, 32);
            btnToggleVacation.TabIndex = 3;
            btnToggleVacation.Text = "ON";
            btnToggleVacation.UseVisualStyleBackColor = false;
            btnToggleVacation.Click += btnMorningToggle_Click;
            // 
            // btnDeleteVacation
            // 
            btnDeleteVacation.BackColor = Color.FromArgb(165, 45, 75);
            btnDeleteVacation.ForeColor = Color.White;
            btnDeleteVacation.Location = new Point(912, 6);
            btnDeleteVacation.Name = "btnDeleteVacation";
            btnDeleteVacation.Size = new Size(105, 32);
            btnDeleteVacation.TabIndex = 4;
            btnDeleteVacation.Text = "Delete";
            btnDeleteVacation.UseVisualStyleBackColor = false;
            btnDeleteVacation.Click += btnDeleteRule_Click;
            // 
            // rowMotion
            // 
            rowMotion.BackColor = Color.FromArgb(34, 42, 82);
            rowMotion.Controls.Add(motionRule);
            rowMotion.Controls.Add(motionTrigger);
            rowMotion.Controls.Add(motionAction);
            rowMotion.Controls.Add(btnToggleMotion);
            rowMotion.Controls.Add(btnDeleteMotion);
            rowMotion.Location = new Point(0, 192);
            rowMotion.Margin = new Padding(0, 0, 0, 4);
            rowMotion.Name = "rowMotion";
            rowMotion.Size = new Size(1040, 44);
            rowMotion.TabIndex = 4;
            // 
            // motionRule
            // 
            motionRule.ForeColor = Color.White;
            motionRule.Location = new Point(10, 12);
            motionRule.Name = "motionRule";
            motionRule.Size = new Size(220, 25);
            motionRule.TabIndex = 0;
            motionRule.Text = "Motion Rule";
            // 
            // motionTrigger
            // 
            motionTrigger.ForeColor = Color.White;
            motionTrigger.Location = new Point(240, 12);
            motionTrigger.Name = "motionTrigger";
            motionTrigger.Size = new Size(230, 25);
            motionTrigger.TabIndex = 1;
            motionTrigger.Text = "Motion after 10 PM";
            // 
            // motionAction
            // 
            motionAction.ForeColor = Color.White;
            motionAction.Location = new Point(485, 12);
            motionAction.Name = "motionAction";
            motionAction.Size = new Size(315, 25);
            motionAction.TabIndex = 2;
            motionAction.Text = "Lights 40%, notification";
            // 
            // btnToggleMotion
            // 
            btnToggleMotion.BackColor = Color.FromArgb(115, 68, 230);
            btnToggleMotion.ForeColor = Color.White;
            btnToggleMotion.Location = new Point(812, 6);
            btnToggleMotion.Name = "btnToggleMotion";
            btnToggleMotion.Size = new Size(90, 32);
            btnToggleMotion.TabIndex = 3;
            btnToggleMotion.Text = "ON";
            btnToggleMotion.UseVisualStyleBackColor = false;
            btnToggleMotion.Click += btnMorningToggle_Click;
            // 
            // btnDeleteMotion
            // 
            btnDeleteMotion.BackColor = Color.FromArgb(165, 45, 75);
            btnDeleteMotion.ForeColor = Color.White;
            btnDeleteMotion.Location = new Point(912, 6);
            btnDeleteMotion.Name = "btnDeleteMotion";
            btnDeleteMotion.Size = new Size(105, 32);
            btnDeleteMotion.TabIndex = 4;
            btnDeleteMotion.Text = "Delete";
            btnDeleteMotion.UseVisualStyleBackColor = false;
            btnDeleteMotion.Click += btnDeleteRule_Click;
            // 
            // pnlVacation
            // 
            pnlVacation.BackColor = Color.Transparent;
            pnlVacation.BackgroundImage = Properties.Resources.Screenshot_2026_11_03_021208;
            pnlVacation.BackgroundImageLayout = ImageLayout.Stretch;
            pnlVacation.Controls.Add(pnlvacationBottom);
            pnlVacation.Controls.Add(lblvacationStatus);
            pnlVacation.Controls.Add(lblVacation);
            pnlVacation.Controls.Add(lblVacationDesc);
            pnlVacation.Location = new Point(1150, 117);
            pnlVacation.Name = "pnlVacation";
            pnlVacation.Size = new Size(307, 228);
            pnlVacation.TabIndex = 5;
            // 
            // pnlvacationBottom
            // 
            pnlvacationBottom.BackColor = Color.RoyalBlue;
            pnlvacationBottom.Controls.Add(btnplay4);
            pnlvacationBottom.Controls.Add(lblvacatiomode);
            pnlvacationBottom.Location = new Point(10, 173);
            pnlvacationBottom.Name = "pnlvacationBottom";
            pnlvacationBottom.Size = new Size(235, 36);
            pnlvacationBottom.TabIndex = 4;
            // 
            // btnplay4
            // 
            btnplay4.BackColor = Color.FromArgb(128, 128, 255);
            btnplay4.FlatAppearance.BorderSize = 0;
            btnplay4.FlatStyle = FlatStyle.Flat;
            btnplay4.ForeColor = Color.White;
            btnplay4.Location = new Point(203, 0);
            btnplay4.Name = "btnplay4";
            btnplay4.Size = new Size(29, 33);
            btnplay4.TabIndex = 1;
            btnplay4.Text = "▶";
            btnplay4.UseVisualStyleBackColor = false;
            btnplay4.Click += btnVacationPlay_Click;
            // 
            // lblvacatiomode
            // 
            lblvacatiomode.AutoSize = true;
            lblvacatiomode.BackColor = Color.Transparent;
            lblvacatiomode.Font = new Font("Segoe UI", 7F);
            lblvacatiomode.ForeColor = Color.White;
            lblvacatiomode.Location = new Point(3, 10);
            lblvacatiomode.Name = "lblvacatiomode";
            lblvacatiomode.Size = new Size(105, 15);
            lblvacatiomode.TabIndex = 0;
            lblvacatiomode.Text = "▣ Nov 20 - Nov 27";
            // 
            // lblvacationStatus
            // 
            lblvacationStatus.AutoSize = true;
            lblvacationStatus.Font = new Font("Segoe UI", 9F, FontStyle.Bold, GraphicsUnit.Point, 0);
            lblvacationStatus.ForeColor = Color.LimeGreen;
            lblvacationStatus.Location = new Point(256, 12);
            lblvacationStatus.Name = "lblvacationStatus";
            lblvacationStatus.Size = new Size(42, 20);
            lblvacationStatus.TabIndex = 3;
            lblvacationStatus.Text = "● On";
            // 
            // lblVacation
            // 
            lblVacation.AutoSize = true;
            lblVacation.BackColor = Color.Transparent;
            lblVacation.Font = new Font("Segoe UI", 10.8F, FontStyle.Bold, GraphicsUnit.Point, 0);
            lblVacation.ForeColor = Color.FromArgb(192, 255, 255);
            lblVacation.Location = new Point(10, 120);
            lblVacation.Name = "lblVacation";
            lblVacation.Size = new Size(140, 25);
            lblVacation.TabIndex = 1;
            lblVacation.Text = "Vacation Mode";
            // 
            // lblVacationDesc
            // 
            lblVacationDesc.AutoSize = true;
            lblVacationDesc.BackColor = Color.Transparent;
            lblVacationDesc.Font = new Font("Segoe UI", 7.8F, FontStyle.Regular, GraphicsUnit.Point, 0);
            lblVacationDesc.ForeColor = Color.SkyBlue;
            lblVacationDesc.Location = new Point(10, 145);
            lblVacationDesc.Name = "lblVacationDesc";
            lblVacationDesc.Size = new Size(138, 17);
            lblVacationDesc.TabIndex = 2;
            lblVacationDesc.Text = "Long-term away setup";
            // 
            // pnlNight
            // 
            pnlNight.BackColor = Color.Transparent;
            pnlNight.BackgroundImage = Properties.Resources.Screenshot_2026_11_03_021126;
            pnlNight.BackgroundImageLayout = ImageLayout.Stretch;
            pnlNight.Controls.Add(pnlnightBottom);
            pnlNight.Controls.Add(lblnightStatus);
            pnlNight.Controls.Add(lblNight);
            pnlNight.Controls.Add(lblNightDesc);
            pnlNight.Location = new Point(794, 117);
            pnlNight.Name = "pnlNight";
            pnlNight.Size = new Size(307, 228);
            pnlNight.TabIndex = 11;
            // 
            // pnlnightBottom
            // 
            pnlnightBottom.BackColor = Color.SlateBlue;
            pnlnightBottom.Controls.Add(btnplay3);
            pnlnightBottom.Controls.Add(lblnightmode);
            pnlnightBottom.Location = new Point(10, 173);
            pnlnightBottom.Name = "pnlnightBottom";
            pnlnightBottom.Size = new Size(235, 36);
            pnlnightBottom.TabIndex = 4;
            // 
            // btnplay3
            // 
            btnplay3.BackColor = Color.FromArgb(128, 128, 255);
            btnplay3.FlatAppearance.BorderSize = 0;
            btnplay3.FlatStyle = FlatStyle.Flat;
            btnplay3.ForeColor = Color.White;
            btnplay3.Location = new Point(203, 0);
            btnplay3.Name = "btnplay3";
            btnplay3.Size = new Size(29, 33);
            btnplay3.TabIndex = 1;
            btnplay3.Text = "▶";
            btnplay3.UseVisualStyleBackColor = false;
            btnplay3.Click += btnNightPlay_Click;
            // 
            // lblnightmode
            // 
            lblnightmode.AutoSize = true;
            lblnightmode.BackColor = Color.Transparent;
            lblnightmode.Font = new Font("Segoe UI", 7F);
            lblnightmode.ForeColor = Color.White;
            lblnightmode.Location = new Point(3, 10);
            lblnightmode.Name = "lblnightmode";
            lblnightmode.Size = new Size(105, 15);
            lblnightmode.TabIndex = 0;
            lblnightmode.Text = "◷ 11:00 PM (Daily)";
            // 
            // lblnightStatus
            // 
            lblnightStatus.AutoSize = true;
            lblnightStatus.Font = new Font("Segoe UI", 9F, FontStyle.Bold, GraphicsUnit.Point, 0);
            lblnightStatus.ForeColor = Color.LimeGreen;
            lblnightStatus.Location = new Point(252, 12);
            lblnightStatus.Name = "lblnightStatus";
            lblnightStatus.Size = new Size(42, 20);
            lblnightStatus.TabIndex = 3;
            lblnightStatus.Text = "● On";
            // 
            // lblNight
            // 
            lblNight.AutoSize = true;
            lblNight.BackColor = Color.Transparent;
            lblNight.Font = new Font("Segoe UI", 10.8F, FontStyle.Bold, GraphicsUnit.Point, 0);
            lblNight.ForeColor = Color.FromArgb(128, 128, 255);
            lblNight.Location = new Point(10, 120);
            lblNight.Name = "lblNight";
            lblNight.Size = new Size(114, 25);
            lblNight.TabIndex = 1;
            lblNight.Text = "Night Mode";
            // 
            // lblNightDesc
            // 
            lblNightDesc.AutoSize = true;
            lblNightDesc.BackColor = Color.Transparent;
            lblNightDesc.Font = new Font("Segoe UI", 7.8F, FontStyle.Regular, GraphicsUnit.Point, 0);
            lblNightDesc.ForeColor = Color.SlateBlue;
            lblNightDesc.Location = new Point(10, 145);
            lblNightDesc.Name = "lblNightDesc";
            lblNightDesc.Size = new Size(155, 17);
            lblNightDesc.TabIndex = 2;
            lblNightDesc.Text = "Get comfortable and rest";
            // 
            // pnlAway
            // 
            pnlAway.BackColor = Color.Transparent;
            pnlAway.BackgroundImage = Properties.Resources.Screenshot_2026_11_03_021030;
            pnlAway.BackgroundImageLayout = ImageLayout.Stretch;
            pnlAway.Controls.Add(pnlawayBottom);
            pnlAway.Controls.Add(lblawayStatus);
            pnlAway.Controls.Add(lblAway);
            pnlAway.Controls.Add(lblAwayDesc);
            pnlAway.Location = new Point(438, 117);
            pnlAway.Name = "pnlAway";
            pnlAway.Size = new Size(307, 228);
            pnlAway.TabIndex = 10;
            // 
            // pnlawayBottom
            // 
            pnlawayBottom.BackColor = Color.MidnightBlue;
            pnlawayBottom.Controls.Add(btnplay2);
            pnlawayBottom.Controls.Add(lblawaymode);
            pnlawayBottom.Location = new Point(10, 173);
            pnlawayBottom.Name = "pnlawayBottom";
            pnlawayBottom.Size = new Size(235, 36);
            pnlawayBottom.TabIndex = 4;
            // 
            // btnplay2
            // 
            btnplay2.BackColor = Color.Navy;
            btnplay2.FlatAppearance.BorderSize = 0;
            btnplay2.FlatStyle = FlatStyle.Flat;
            btnplay2.ForeColor = Color.White;
            btnplay2.Location = new Point(203, 0);
            btnplay2.Name = "btnplay2";
            btnplay2.Size = new Size(29, 33);
            btnplay2.TabIndex = 1;
            btnplay2.Text = "▶";
            btnplay2.UseVisualStyleBackColor = false;
            btnplay2.Click += btnAwayPlay_Click;
            // 
            // lblawaymode
            // 
            lblawaymode.AutoSize = true;
            lblawaymode.BackColor = Color.Transparent;
            lblawaymode.Font = new Font("Segoe UI", 7F);
            lblawaymode.ForeColor = Color.White;
            lblawaymode.Location = new Point(3, 10);
            lblawaymode.Name = "lblawaymode";
            lblawaymode.Size = new Size(141, 15);
            lblawaymode.TabIndex = 0;
            lblawaymode.Text = "⌂ When nobody is home";
            // 
            // lblawayStatus
            // 
            lblawayStatus.AutoSize = true;
            lblawayStatus.Font = new Font("Segoe UI", 9F, FontStyle.Bold, GraphicsUnit.Point, 0);
            lblawayStatus.ForeColor = Color.LimeGreen;
            lblawayStatus.Location = new Point(250, 12);
            lblawayStatus.Name = "lblawayStatus";
            lblawayStatus.Size = new Size(42, 20);
            lblawayStatus.TabIndex = 3;
            lblawayStatus.Text = "● On";
            // 
            // lblAway
            // 
            lblAway.AutoSize = true;
            lblAway.BackColor = Color.Transparent;
            lblAway.Font = new Font("Segoe UI", 10.8F, FontStyle.Bold, GraphicsUnit.Point, 0);
            lblAway.ForeColor = Color.LightSteelBlue;
            lblAway.Location = new Point(10, 120);
            lblAway.Name = "lblAway";
            lblAway.Size = new Size(113, 25);
            lblAway.TabIndex = 1;
            lblAway.Text = "Away Mode";
            // 
            // lblAwayDesc
            // 
            lblAwayDesc.AutoSize = true;
            lblAwayDesc.BackColor = Color.Transparent;
            lblAwayDesc.Font = new Font("Segoe UI", 7.8F, FontStyle.Regular, GraphicsUnit.Point, 0);
            lblAwayDesc.ForeColor = Color.CornflowerBlue;
            lblAwayDesc.Location = new Point(10, 145);
            lblAwayDesc.Name = "lblAwayDesc";
            lblAwayDesc.Size = new Size(147, 17);
            lblAwayDesc.TabIndex = 2;
            lblAwayDesc.Text = "Secure and save energy";
            // 
            // auth
            // 
            AutoScaleDimensions = new SizeF(8F, 20F);
            AutoScaleMode = AutoScaleMode.Font;
            AutoScroll = true;
            BackColor = Color.FromArgb(10, 15, 38);
            Controls.Add(pnlContent);
            Name = "auth";
            Size = new Size(1553, 975);
            pnlAutomationHeader.ResumeLayout(false);
            pnlAutomationHeader.PerformLayout();
            pnlMorning.ResumeLayout(false);
            pnlMorning.PerformLayout();
            pnlMorningBottom.ResumeLayout(false);
            pnlMorningBottom.PerformLayout();
            pnlSchedule.ResumeLayout(false);
            pnlSchedule.PerformLayout();
            pnlTriggers.ResumeLayout(false);
            pnlTriggers.PerformLayout();
            panel4.ResumeLayout(false);
            panel4.PerformLayout();
            panel5.ResumeLayout(false);
            panel5.PerformLayout();
            panel6.ResumeLayout(false);
            panel6.PerformLayout();
            panel8.ResumeLayout(false);
            panel8.PerformLayout();
            panel11.ResumeLayout(false);
            panel11.PerformLayout();
            panel3.ResumeLayout(false);
            panel3.PerformLayout();
            panel2.ResumeLayout(false);
            panel2.PerformLayout();
            pnlContent.ResumeLayout(false);
            pnlOverview.ResumeLayout(false);
            rulesPanel.ResumeLayout(false);
            rulesPanel.PerformLayout();
            ruleRows.ResumeLayout(false);
            rowMorning.ResumeLayout(false);
            rowAway.ResumeLayout(false);
            rowNight.ResumeLayout(false);
            rowVacation.ResumeLayout(false);
            rowMotion.ResumeLayout(false);
            pnlVacation.ResumeLayout(false);
            pnlVacation.PerformLayout();
            pnlvacationBottom.ResumeLayout(false);
            pnlvacationBottom.PerformLayout();
            pnlNight.ResumeLayout(false);
            pnlNight.PerformLayout();
            pnlnightBottom.ResumeLayout(false);
            pnlnightBottom.PerformLayout();
            pnlAway.ResumeLayout(false);
            pnlAway.PerformLayout();
            pnlawayBottom.ResumeLayout(false);
            pnlawayBottom.PerformLayout();
            ResumeLayout(false);
        }

        #endregion

        private Panel pnlAutomationHeader;
        private Panel pnlMorning;
        private Panel pnlSchedule;
        private Panel pnlTriggers;
        private Label lblDescription;
        private Label lblTitle;
        private Label lblSection;
        private Button btnSchedule;
        private Button btnCreateRule;
        private Button btnCreateRoutine;
        private Panel pnlContent;
        private Label lblMorningDesc;
        private Label lblMorning;
        private Panel pnlMorningBottom;
        private Label lblMorningStatus;
        private Label lblMorningTime;
        private Button btnplay1;
        private Panel pnlVacation;
        private Panel pnlvacationBottom;
        private Button btnplay4;
        private Label lblvacatiomode;
        private Label lblvacationStatus;
        private Label lblVacation;
        private Label lblVacationDesc;
        private Panel pnlNight;
        private Panel pnlnightBottom;
        private Button btnplay3;
        private Label lblnightmode;
        private Label lblnightStatus;
        private Label lblNight;
        private Label lblNightDesc;
        private Panel pnlAway;
        private Panel pnlawayBottom;
        private Button btnplay2;
        private Label lblawaymode;
        private Label lblawayStatus;
        private Label lblAway;
        private Label lblAwayDesc;
        private Label lblScheduleTitle;
        private Panel rulesPanel;
        private Label rulesTitle;
        private TextBox txtSearch;
        private Label tableHeader;
        private FlowLayoutPanel ruleRows;
        private Panel rowMorning;
        private Label morningRule;
        private Label morningTrigger;
        private Label morningAction;
        private Button btnToggleMorning;
        private Button btnDeleteMorning;
        private Panel rowAway;
        private Label awayRule;
        private Label awayTrigger;
        private Label awayAction;
        private Button btnToggleAway;
        private Button btnDeleteAway;
        private Panel rowNight;
        private Label nightRule;
        private Label nightTrigger;
        private Label nightAction;
        private Button btnToggleNight;
        private Button btnDeleteNight;
        private Panel rowVacation;
        private Label vacationRule;
        private Label vacationTrigger;
        private Label vacationAction;
        private Button btnToggleVacation;
        private Button btnDeleteVacation;
        private Panel rowMotion;
        private Label motionRule;
        private Label motionTrigger;
        private Label motionAction;
        private Button btnToggleMotion;
        private Button btnDeleteMotion;
        private Label lbltriggerddesc;
        private Label lblTriggersTitle;
        private Panel panel4;
        private Panel panel5;
        private Panel panel6;
        private Panel panel8;
        private Panel panel11;
        private Panel panel3;
        private Panel panel2;
        private Panel pnlOverview;
        private Label label4;
        private Label overviewTitle;
        private Label lblActivity;
        private Label lblLightLevel;
        private Label lblMotion;
        private Label label7;
        private Label lblHumidity;
        private Label lblTemperature;
        private Label lblDoor;
        private Label lblLocation;
        private Label lblTime;
        private FlowLayoutPanel flpRoutines;
        private FlowLayoutPanel flpSavedTriggers;
        private Label lblSavedTriggers;
    }
}
