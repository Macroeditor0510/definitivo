using System.ComponentModel;
using System.Diagnostics;

namespace VZXESP;

public partial class MainForm
{
    private void DiscordLink_LinkClicked(object? sender, LinkLabelLinkClickedEventArgs e)
    {
        OpenCreditLink(ProjectCredits.Discord);
    }

    private void YouTubeLink_LinkClicked(object? sender, LinkLabelLinkClickedEventArgs e)
    {
        OpenCreditLink(ProjectCredits.YouTube);
    }

    private void OpenCreditLink(string address)
    {
        try
        {
            Process.Start(new ProcessStartInfo(address) { UseShellExecute = true });
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException)
        {
            MessageBox.Show(this, "Não foi possível abrir o link no navegador.", "BASE VZX C#", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }
}
