using System.Diagnostics;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Navigation;
using LilCalendar.Infrastructure;

namespace LilCalendar;

internal partial class ConnectionSettingsWindow : Window
{
    private readonly AppSettings settings;

    public ConnectionSettingsWindow(AppSettings settings)
    {
        this.settings = settings;
        InitializeComponent();
        ClientIdBox.Text = settings.ClientId ?? string.Empty;
        TenantBox.Text = settings.TenantId ?? string.Empty;
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        NativeMethods.SetDarkTitleBar(new WindowInteropHelper(this).Handle, ThemeManager.IsDark);
    }

    /// <summary>Accepts a tenant GUID, a domain name, or one of the well-known authorities.</summary>
    internal static bool IsValidTenant(string tenant) =>
        tenant.Length == 0
        || Guid.TryParse(tenant, out _)
        || tenant is "organizations" or "common" or "consumers"
        || DomainPattern().IsMatch(tenant);

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        var clientId = ClientIdBox.Text.Trim();
        var tenant = TenantBox.Text.Trim();

        if (clientId.Length > 0 && !Guid.TryParse(clientId, out _))
        {
            ShowError("The application (client) ID should be a GUID, such as 00000000-0000-0000-0000-000000000000.");
            ClientIdBox.Focus();
            ClientIdBox.SelectAll();
            return;
        }

        if (!IsValidTenant(tenant))
        {
            ShowError("The tenant should be a directory (tenant) ID, a domain such as contoso.com, or \"organizations\".");
            TenantBox.Focus();
            TenantBox.SelectAll();
            return;
        }

        var normalizedClientId = clientId.Length == 0 ? null : Guid.Parse(clientId).ToString();
        var normalizedTenant = tenant.Length == 0 ? null : tenant;
        if (!string.Equals(normalizedClientId, settings.ClientId, StringComparison.OrdinalIgnoreCase)
            || !string.Equals(normalizedTenant, settings.TenantId, StringComparison.OrdinalIgnoreCase))
        {
            settings.HomeAccountId = null;
            settings.SignedOut = false;
        }

        settings.ClientId = normalizedClientId;
        settings.TenantId = normalizedTenant;
        settings.Save();
        DialogResult = true;
    }

    private void ShowError(string message)
    {
        ErrorText.Text = message;
        ErrorText.Visibility = Visibility.Visible;
    }

    private void Hyperlink_RequestNavigate(object sender, RequestNavigateEventArgs e)
    {
        try
        {
            Process.Start(new ProcessStartInfo(e.Uri.AbsoluteUri) { UseShellExecute = true });
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            Log.Warn($"Couldn't open the browser ({ex.GetType().Name}).");
        }

        e.Handled = true;
    }

    [GeneratedRegex(@"^(?=.{1,253}$)([a-zA-Z0-9]([a-zA-Z0-9-]{0,61}[a-zA-Z0-9])?\.)+[a-zA-Z]{2,63}$")]
    private static partial Regex DomainPattern();
}
