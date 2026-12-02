using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace WinFormsApp2.UserControls
{
    public partial class Form1 : Form
    {
        public Form1()
        {
            InitializeComponent();
            WinFormsApp2.Controls.RoundedUIHelper.ApplyToForm(this, popup: true);
        }
    }
}
