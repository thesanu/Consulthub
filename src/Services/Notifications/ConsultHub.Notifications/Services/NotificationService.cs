using System.Net.Http.Json;
using System.Threading.Channels;
using ConsultHub.Logic.Notifications;
using ConsultHub.Notifications.Data;
using ConsultHub.Notifications.Domain;
using ConsultHub.Shared.Errors;
using ConsultHub.Shared.Http;
using Microsoft.EntityFrameworkCore;

namespace ConsultHub.Notifications.Services;

public sealed record IdentityContact(Guid UserId, string Email, string FullName, string? Phone);
public sealed record NotificationDto(Guid Id, string Kind, string Title, string Body, string? Link, DateTime CreatedAt, bool Read);
public sealed record NotificationList(int Unread, IReadOnlyList<NotificationDto> Items);
public sealed record PreferencesDto(bool Email, bool Sms, bool Push, bool WhatsApp, bool SmsAvailable, bool PushAvailable, bool WhatsAppAvailable);
public sealed record PreferencesRequest(bool Email, bool Sms, bool Push, bool WhatsApp);
public sealed record DeviceRequest(string? Token, string? Platform);

/// <summary>Looks up where to reach a user (email, verified phone) from the identity service.</summary>
public sealed class IdentityClient(HttpClient http)
{
    public async Task<IdentityContact?> GetContactAsync(Guid userId, CancellationToken ct)
    {
        try { return await http.GetFromJsonAsync<IdentityContact>($"internal/users/{userId}/contact", ct); }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or InvalidOperationException) { return null; }
    }
}

/// <summary>Other services drop requests here and get an immediate 202; a background worker does the slow provider calls.</summary>
public sealed class NotificationQueue
{
    private readonly Channel<NotifyRequest> _channel = Channel.CreateBounded<NotifyRequest>(new BoundedChannelOptions(1000) { FullMode = BoundedChannelFullMode.DropOldest });
    public bool TryEnqueue(NotifyRequest request) => _channel.Writer.TryWrite(request);
    public IAsyncEnumerable<NotifyRequest> ReadAllAsync(CancellationToken ct) => _channel.Reader.ReadAllAsync(ct);
}

public sealed class NotificationWorker(NotificationQueue queue, IServiceScopeFactory scopes, ILogger<NotificationWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var request in queue.ReadAllAsync(stoppingToken))
        {
            try
            {
                using var scope = scopes.CreateScope();
                await scope.ServiceProvider.GetRequiredService<NotificationService>().DeliverAsync(request, stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Notification '{Kind}' for {UserId} failed.", request.Kind, request.UserId);
            }
        }
    }
}

public sealed class NotificationService(
    NotificationsDbContext db,
    IdentityClient identity,
    IEnumerable<INotificationChannel> channels,
    TimeProvider clock,
    ILogger<NotificationService> logger)
{
    private DateTime Now => clock.GetUtcNow().UtcDateTime;
    private INotificationChannel? Channel(string name) => channels.FirstOrDefault(c => c.Name == name);
    private bool Available(string name) => Channel(name)?.Available == true;

    // ------------------------------------------------------------ delivery
    public async Task DeliverAsync(NotifyRequest request, CancellationToken ct)
    {
        var template = NotificationTemplates.Get(request.Kind);
        var data = request.Data ?? new Dictionary<string, string>();
        var title = NotificationTemplates.Render(template.Title, data);
        var text = NotificationTemplates.Render(template.Body, data);
        var sms = template.SmsBody is null ? null : NotificationTemplates.Render(template.SmsBody, data);

        // 1) always keep an in-app copy
        db.InApp.Add(new InAppNotification { UserId = request.UserId, Kind = request.Kind, Title = Cap(title, 200), Body = Cap(text, 1000), Link = SafeLink(request.Link), CreatedAt = Now });
        await db.SaveChangesAsync(ct);

        // 2) external channels
        var contact = await identity.GetContactAsync(request.UserId, ct);
        if (contact is null)
        {
            await LogAsync(request, "email", "-", "skipped", "contact lookup failed", ct);
            return;
        }

        var prefs = await db.Preferences.AsNoTracking().SingleOrDefaultAsync(p => p.UserId == request.UserId, ct) ?? new NotificationPreference { UserId = request.UserId };
        var devices = await db.Devices.Where(d => d.UserId == request.UserId).ToListAsync(ct);
        var recipient = new Recipient(request.UserId, contact.Email, contact.FullName, contact.Phone, devices.Select(d => d.Token).ToList());
        var message = new ChannelMessage(recipient, request.Kind, title, text, sms, SafeLink(request.Link));

        if (template.Transactional || prefs.Email) await SendAsync("email", message, request, devices, ct);
        if (prefs.Sms && sms is not null && contact.Phone is not null) await SendAsync("sms", message, request, devices, ct);
        if (prefs.Push && devices.Count > 0) await SendAsync("push", message, request, devices, ct);
        if (prefs.WhatsApp && sms is not null && contact.Phone is not null) await SendAsync("whatsapp", message, request, devices, ct);
    }

    private async Task SendAsync(string name, ChannelMessage message, NotifyRequest request, List<DeviceToken> devices, CancellationToken ct)
    {
        var channel = Channel(name);
        if (channel is null || !channel.Available) { await LogAsync(request, name, "-", "skipped", "not configured", ct); return; }
        try
        {
            var result = await channel.SendAsync(message, ct);
            await LogAsync(request, name, result.Provider, result.Sent ? "sent" : "failed", result.Error, ct);
            if (result.DeadTokens is { Count: > 0 })
            {
                db.Devices.RemoveRange(devices.Where(d => result.DeadTokens.Contains(d.Token)));
                await db.SaveChangesAsync(ct);
            }
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Channel {Channel} failed for {Kind}.", name, request.Kind);
            await LogAsync(request, name, "-", "failed", "provider unreachable", ct);
        }
    }

    private async Task LogAsync(NotifyRequest request, string channel, string provider, string status, string? error, CancellationToken ct)
    {
        db.Deliveries.Add(new DeliveryLog { UserId = request.UserId, Kind = request.Kind, Channel = channel, Provider = provider, Status = status, Error = error, CreatedAt = Now });
        await db.SaveChangesAsync(ct);
    }

    // ------------------------------------------------------------ in-app inbox
    public async Task<NotificationList> ListAsync(Guid userId, CancellationToken ct)
    {
        var unread = await db.InApp.CountAsync(n => n.UserId == userId && n.ReadAt == null, ct);
        var items = await db.InApp.AsNoTracking().Where(n => n.UserId == userId).OrderByDescending(n => n.CreatedAt).Take(30)
            .Select(n => new NotificationDto(n.Id, n.Kind, n.Title, n.Body, n.Link, n.CreatedAt, n.ReadAt != null)).ToListAsync(ct);
        return new NotificationList(unread, items);
    }

    public async Task MarkReadAsync(Guid userId, Guid id, CancellationToken ct)
    {
        var n = await db.InApp.SingleOrDefaultAsync(x => x.Id == id && x.UserId == userId, ct) ?? throw AppException.NotFound("not_found", "Notification not found.");
        n.ReadAt ??= Now;
        await db.SaveChangesAsync(ct);
    }

    public async Task MarkAllReadAsync(Guid userId, CancellationToken ct)
    {
        var unread = await db.InApp.Where(n => n.UserId == userId && n.ReadAt == null).ToListAsync(ct);
        foreach (var n in unread) n.ReadAt = Now;
        await db.SaveChangesAsync(ct);
    }

    // ------------------------------------------------------------ preferences and devices
    public async Task<PreferencesDto> GetPreferencesAsync(Guid userId, CancellationToken ct)
    {
        var p = await db.Preferences.AsNoTracking().SingleOrDefaultAsync(x => x.UserId == userId, ct) ?? new NotificationPreference { UserId = userId };
        return new PreferencesDto(p.Email, p.Sms, p.Push, p.WhatsApp, Available("sms"), Available("push"), Available("whatsapp"));
    }

    public async Task<PreferencesDto> SavePreferencesAsync(Guid userId, PreferencesRequest r, CancellationToken ct)
    {
        var p = await db.Preferences.SingleOrDefaultAsync(x => x.UserId == userId, ct);
        if (p is null) { p = new NotificationPreference { UserId = userId }; db.Preferences.Add(p); }
        p.Email = r.Email; p.Sms = r.Sms; p.Push = r.Push; p.WhatsApp = r.WhatsApp; p.UpdatedAt = Now;
        await db.SaveChangesAsync(ct);
        return await GetPreferencesAsync(userId, ct);
    }

    public async Task RegisterDeviceAsync(Guid userId, DeviceRequest r, CancellationToken ct)
    {
        var token = r.Token?.Trim() ?? "";
        var platform = r.Platform?.Trim().ToLowerInvariant() ?? "";
        if (token.Length is < 20 or > 512) throw AppException.BadRequest("validation_failed", "Invalid device token.");
        if (platform is not ("android" or "ios" or "web")) throw AppException.BadRequest("validation_failed", "Platform must be android, ios or web.");

        var existing = await db.Devices.SingleOrDefaultAsync(d => d.Token == token, ct);
        if (existing is null) db.Devices.Add(new DeviceToken { UserId = userId, Token = token, Platform = platform, CreatedAt = Now });
        else existing.UserId = userId; // a phone changed hands
        await db.SaveChangesAsync(ct);
    }

    public async Task RemoveDeviceAsync(Guid userId, string? token, CancellationToken ct)
    {
        var device = await db.Devices.SingleOrDefaultAsync(d => d.Token == token && d.UserId == userId, ct);
        if (device is not null) { db.Devices.Remove(device); await db.SaveChangesAsync(ct); }
    }

    private static string Cap(string s, int max) => s.Length <= max ? s : s[..max];

    /// <summary>Only relative app links are allowed, so a notification can never point users to an outside site.</summary>
    private static string? SafeLink(string? link) =>
        !string.IsNullOrWhiteSpace(link) && link.StartsWith('/') && !link.StartsWith("//") ? Cap(link, 300) : null;
}
