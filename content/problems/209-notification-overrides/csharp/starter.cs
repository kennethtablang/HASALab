public class Notification
{
    public string Recipient { get; }
    public string Message { get; }

    public Notification(string recipient, string message)
    {
        Recipient = recipient;
        Message = message;
    }

    public virtual string Channel() => "NOTE";
    public virtual string FormatMessage(string text) => text;
    public virtual int Cost() => 0;

    // Not virtual: subclasses cannot override Send().
    public string Send() => $"[{Channel()}] to {Recipient}: {FormatMessage(Message)}";
}

public class EmailNotification : Notification
{
    public EmailNotification(string recipient, string message) : base(recipient, message) { }

    // TODO: override Channel(), FormatMessage(text) and Cost()
}

public class SmsNotification : Notification
{
    public SmsNotification(string recipient, string message) : base(recipient, message) { }

    // TODO: override Channel(), FormatMessage(text) and Cost()
}

public class UrgentSms : SmsNotification
{
    public UrgentSms(string recipient, string message) : base(recipient, message) { }

    // TODO: override Channel(), FormatMessage(text) and Cost(), reusing SmsNotification's versions
}
