using System.Runtime.InteropServices.WindowsRuntime;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Mirrly.Services;
using Windows.ApplicationModel.DataTransfer;
using Windows.Storage.Streams;
using Windows.System;
using Windows.UI;

namespace Mirrly.Pages;

public sealed partial class SupportPage : Page
{
    private const string CloudTipsUrl = "https://pay.cloudtips.ru/p/e8c24aee";
    private const string YandexTipsUrl = "https://tips.yandex.ru/guest/payment/3754149";
    private const string DaLinkUrl = "https://dalink.to/cartneyzix";
    private const string CryptoTonAddress = "UQB7l819Ov3h35PGVn2O35xiDZhMSenXbTVyDFYmA22OOOiN";
    private const string CryptoTronAddress = "TJM5rwzE3YDn6txr9mA85BkVpoaQ1gNHdX";
    private const string CryptoEthAddress = "0x8b84c9364e9098EB001815ad6ccDcf0Ac336c2D6";

    private sealed record CryptoNetworkSpec(
        string Key,
        string Title,
        string Badge,
        string Address,
        MirrlyQrStyleKind QrStyle,
        Color AccentColor);

    private static readonly IReadOnlyDictionary<string, CryptoNetworkSpec> CryptoNetworks =
        new Dictionary<string, CryptoNetworkSpec>(StringComparer.OrdinalIgnoreCase)
        {
            ["ton"] = new CryptoNetworkSpec("ton", "USDT (TON)", "TON", CryptoTonAddress, MirrlyQrStyleKind.CryptoTon, Color.FromArgb(255, 0, 152, 234)),
            ["tron"] = new CryptoNetworkSpec("tron", "USDT (TRC20)", "TRON · TRC20", CryptoTronAddress, MirrlyQrStyleKind.CryptoTron, Color.FromArgb(255, 239, 68, 68)),
            ["eth"] = new CryptoNetworkSpec("eth", "USDT (ERC20)", "Ethereum · ERC20", CryptoEthAddress, MirrlyQrStyleKind.CryptoEth, Color.FromArgb(255, 129, 140, 248)),
        };

    private static readonly string[] CryptoNetworkKeys = ["ton", "tron", "eth"];

    private sealed record DonationMethodSpec(
        string Key,
        string Title,
        string Badge,
        string Description,
        string Url,
        string ButtonLabel,
        MirrlyQrStyleKind QrStyle,
        bool UseBundledCloudTipsAsset);

    private static readonly IReadOnlyDictionary<string, DonationMethodSpec> Methods =
        new Dictionary<string, DonationMethodSpec>(StringComparer.OrdinalIgnoreCase)
        {
            ["cloudtips"] = new DonationMethodSpec(
                "cloudtips",
                "CloudTips",
                "СБП · Mir Pay",
                "Отсканируйте QR-код камерой телефона или откройте страницу оплаты в браузере.",
                CloudTipsUrl,
                "Открыть CloudTips",
                MirrlyQrStyleKind.CloudTips,
                UseBundledCloudTipsAsset: true),
            ["yandex"] = new DonationMethodSpec(
                "yandex",
                "Яндекс Чаевые",
                "СБП · Яндекс Пэй",
                "Быстрый перевод через СБП или Яндекс Пэй по QR-коду и прямой ссылке.",
                YandexTipsUrl,
                "Открыть Яндекс Чаевые",
                MirrlyQrStyleKind.YandexTips,
                UseBundledCloudTipsAsset: false),
            ["dalink"] = new DonationMethodSpec(
                "dalink",
                "DaLink",
                "Карты · Кошельки",
                "Поддержка банковскими картами и электронными кошельками через DaLink.",
                DaLinkUrl,
                "Открыть DaLink",
                MirrlyQrStyleKind.DaLink,
                UseBundledCloudTipsAsset: false),
        };

    private static readonly string[] MethodKeys = ["cloudtips", "yandex", "dalink", "crypto"];
    private readonly Dictionary<string, BitmapImage> _qrImageCache = new(StringComparer.OrdinalIgnoreCase);

    private string _activeMethodKey = "cloudtips";
    private string _activeCryptoKey = "ton";
    private int _qrSwitchGeneration;

    public SupportPage()
    {
        InitializeComponent();
        Loaded += SupportPage_Loaded;
    }

    private void SupportPage_Loaded(object sender, RoutedEventArgs e)
    {
        ApplyMethodSelection(_activeMethodKey, animateQr: false);
    }

    private async void DonateMethodTab_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string key } ||
            string.Equals(key, _activeMethodKey, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        _activeMethodKey = key;
        await ApplyMethodSelectionAsync(key, animateQr: true);
    }

    private async void CryptoNetworkTab_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string netKey } ||
            string.Equals(netKey, _activeCryptoKey, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        _activeCryptoKey = netKey;
        if (string.Equals(_activeMethodKey, "crypto", StringComparison.OrdinalIgnoreCase))
        {
            await ApplyMethodSelectionAsync("crypto", animateQr: true);
        }
    }

    private void ApplyMethodSelection(string key, bool animateQr) =>
        _ = ApplyMethodSelectionAsync(key, animateQr);

    private async Task ApplyMethodSelectionAsync(string key, bool animateQr)
    {
        var isCrypto = string.Equals(key, "crypto", StringComparison.OrdinalIgnoreCase);
        UpdateTabVisuals(isCrypto ? "crypto" : key);
        CryptoControlsPanel.Visibility = isCrypto ? Visibility.Visible : Visibility.Collapsed;

        DonationMethodSpec qrSpec;
        if (isCrypto)
        {
            var net = CryptoNetworks.TryGetValue(_activeCryptoKey, out var foundNet)
                ? foundNet
                : CryptoNetworks["ton"];
            _activeCryptoKey = net.Key;
            UpdateCryptoNetworkVisuals(net);

            DonateMethodTitleText.Text = net.Title;
            DonateMethodBadgeText.Text = net.Badge;
            DonateMethodDescriptionText.Text = "Отсканируйте QR-код кошельком или скопируйте адрес. Отправляйте только USDT в выбранной сети.";
            CryptoAddressText.Text = net.Address;
            OpenDonateButton.Tag = net.Address;
            OpenDonateButtonText.Text = "Скопировать адрес";
            OpenDonateIcon.Glyph = "\uE8C8";
            AutomationProperties.SetName(OpenDonateButton, $"Скопировать адрес {net.Title}");

            qrSpec = new DonationMethodSpec(
                $"crypto_{net.Key}",
                net.Title,
                net.Badge,
                string.Empty,
                net.Address,
                "Скопировать адрес",
                net.QrStyle,
                UseBundledCloudTipsAsset: false);
        }
        else
        {
            if (!Methods.TryGetValue(key, out var method))
            {
                method = Methods["cloudtips"];
                key = method.Key;
            }

            DonateMethodTitleText.Text = method.Title;
            DonateMethodBadgeText.Text = method.Badge;
            DonateMethodDescriptionText.Text = method.Description;
            OpenDonateButton.Tag = method.Url;
            OpenDonateButtonText.Text = method.ButtonLabel;
            OpenDonateIcon.Glyph = "\uE8A7";
            AutomationProperties.SetName(OpenDonateButton, $"Открыть {method.Title} для поддержки автора");
            qrSpec = method;
        }

        var generation = ++_qrSwitchGeneration;
        try
        {
            var image = await GetOrCreateQrImageAsync(qrSpec);
            if (generation != _qrSwitchGeneration)
            {
                return;
            }

            DonateQrImage.Source = image;
            if (animateQr)
            {
                MirrlyMotion.AnimateReveal(DonateQrImage, fromY: 0f, fromScale: 0.94f, durationMs: 170);
            }
        }
        catch (Exception ex)
        {
            MainWindow.Instance.ShowNotification(
                $"Не удалось сформировать QR-код {qrSpec.Title}: {ex.Message}",
                InfoBarSeverity.Error,
                ex,
                "Support QR");
        }
    }

    private void UpdateCryptoNetworkVisuals(CryptoNetworkSpec activeNet)
    {
        var idleBg = new SolidColorBrush(Color.FromArgb(255, 16, 21, 30));
        var idleBorder = new SolidColorBrush(Color.FromArgb(255, 35, 43, 57));
        var idleFg = new SolidColorBrush(Color.FromArgb(255, 164, 176, 196));
        var activeFg = new SolidColorBrush(Color.FromArgb(255, 244, 248, 255));

        foreach (var netKey in CryptoNetworkKeys)
        {
            if (FindName($"CryptoNet_{netKey}") is Button netButton &&
                CryptoNetworks.TryGetValue(netKey, out var spec))
            {
                var isSelected = string.Equals(netKey, activeNet.Key, StringComparison.OrdinalIgnoreCase);
                netButton.Background = isSelected
                    ? new SolidColorBrush(Color.FromArgb(44, spec.AccentColor.R, spec.AccentColor.G, spec.AccentColor.B))
                    : idleBg;
                netButton.BorderBrush = isSelected
                    ? new SolidColorBrush(spec.AccentColor)
                    : idleBorder;
                netButton.BorderThickness = new Thickness(1);
                netButton.Foreground = isSelected ? activeFg : idleFg;
            }
        }
    }

    private async Task<BitmapImage> GetOrCreateQrImageAsync(DonationMethodSpec method)
    {
        if (_qrImageCache.TryGetValue(method.Key, out var cached))
        {
            return cached;
        }

        if (method.UseBundledCloudTipsAsset)
        {
            var bundledUri = new Uri("ms-appx:///Assets/cloudtips-qr-code.png");
            var bundledImage = new BitmapImage(bundledUri);
            _qrImageCache[method.Key] = bundledImage;
            return bundledImage;
        }

        var pngBytes = await Task.Run(() => MirrlyQrCodeRenderer.RenderDonationQrPng(method.Url, method.QrStyle, pixelSize: 480));
        using var stream = new InMemoryRandomAccessStream();
        await stream.WriteAsync(pngBytes.AsBuffer());
        stream.Seek(0);

        var bitmap = new BitmapImage();
        await bitmap.SetSourceAsync(stream);
        _qrImageCache[method.Key] = bitmap;
        return bitmap;
    }

    private void UpdateTabVisuals(string activeKey)
    {
        var activeBg = new SolidColorBrush(Color.FromArgb(255, 27, 60, 102));
        var activeBorder = new SolidColorBrush(Color.FromArgb(255, 77, 163, 255));
        var activeFg = new SolidColorBrush(Color.FromArgb(255, 244, 248, 255));

        var idleBg = new SolidColorBrush(Color.FromArgb(255, 20, 26, 36));
        var idleBorder = new SolidColorBrush(Color.FromArgb(255, 35, 43, 57));
        var idleFg = new SolidColorBrush(Color.FromArgb(255, 164, 176, 196));

        foreach (var candidateKey in MethodKeys)
        {
            if (FindName($"DonateTab_{candidateKey}") is Button tabButton)
            {
                var isSelected = string.Equals(candidateKey, activeKey, StringComparison.OrdinalIgnoreCase);
                tabButton.Background = isSelected ? activeBg : idleBg;
                tabButton.BorderBrush = isSelected ? activeBorder : idleBorder;
                tabButton.BorderThickness = new Thickness(1);
                tabButton.Foreground = isSelected ? activeFg : idleFg;
            }
        }
    }

    private async void DonateButton_Click(object sender, RoutedEventArgs e)
    {
        if (string.Equals(_activeMethodKey, "crypto", StringComparison.OrdinalIgnoreCase))
        {
            CopyActiveValueWithFeedback();
            return;
        }

        try
        {
            if (sender is not Button button ||
                button.Tag is not string uriText ||
                !Uri.TryCreate(uriText, UriKind.Absolute, out var uri))
            {
                return;
            }

            await Launcher.LaunchUriAsync(uri);
        }
        catch (Exception ex)
        {
            MainWindow.Instance.ShowNotification(
                $"Не удалось открыть ссылку: {ex.Message}",
                InfoBarSeverity.Error,
                ex,
                "Support page");
        }
    }

    private void CopyDonateLinkButton_Click(object sender, RoutedEventArgs e) => CopyActiveValueWithFeedback();

    private void CopyActiveValueWithFeedback()
    {
        var value = OpenDonateButton.Tag as string ?? CloudTipsUrl;
        var package = new DataPackage();
        package.SetText(value);
        Clipboard.SetContent(package);
        _ = MirrlyMotion.FlashIconConfirmAsync(CopyDonateLinkIcon);
        if (string.Equals(_activeMethodKey, "crypto", StringComparison.OrdinalIgnoreCase))
        {
            MainWindow.Instance.ShowNotification(
                $"Адрес {DonateMethodTitleText.Text} скопирован в буфер обмена.",
                InfoBarSeverity.Success);
        }
    }
}
