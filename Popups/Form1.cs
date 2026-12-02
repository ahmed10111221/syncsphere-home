using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace WinFormsApp2.Popups
{
    public partial class lightiningsystem : Form
    {
        public lightiningsystem()
        {
            InitializeComponent();
            WinFormsApp2.Controls.RoundedUIHelper.ApplyToForm(this, popup: true);
        }

        private void btnsave_Click(object sender, EventArgs e)
        {

        }
    }
}
