namespace ConsultHub.Notifications.Domain;

/// <summary>Shown in the bell menu inside the app.</summary>
public class InAppNotification
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public string Kind { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    public string? Link { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? ReadAt { get; set; }
}

public class NotificationPreference
{
    public Guid UserId { get; set; }
    public bool Email { get; set; } = true;
    public bool Sms { get; set; }
    public bool Push { get; set; } = true;
    public bool WhatsApp { get; set; }
    public DateTime UpdatedAt { get; set; }
}

public class DeviceToken
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public string Token { get; set; } = string.Empty;
    public string Platform { get; set; } = "android"; // android | ios | web
    public DateTime CreatedAt { get; set; }
}

/// <summary>What was sent where, for support and cost review. Never stores message text or contact details.</summary>
public class DeliveryLog
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public string Kind { get; set; } = string.Empty;
    public string Channel { get; set; } = string.Empty;
    public string Provider { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty; // sent | failed | skipped
    public string? Error { get; set; }
    public DateTime CreatedAt { get; set; }
}
