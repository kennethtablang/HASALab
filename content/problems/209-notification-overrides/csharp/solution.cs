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

    public override string Channel() => "EMAIL";
    public override string FormatMessage(string text) => base.FormatMessage(text) + " -- sent via HASA Mail";
    public override int Cost() => 1;
}

public class SmsNotification : Notification
{
    public SmsNotification(string recipient, string message) : base(recipient, message) { }

    public override string Channel() => "SMS";

    public override string FormatMessage(string text)
    {
        text = base.FormatMessage(text);
        return text.Length <= 20 ? text : text[..17] + "...";
    }

    public override int Cost() => (Message.Length + 19) / 20;
}

public class UrgentSms : SmsNotification
{
    public UrgentSms(string recipient, string message) : base(recipient, message) { }

    public override string Channel() => "URGENT SMS";
    public override string FormatMessage(string text) => base.FormatMessage(text.ToUpperInvariant());
    public override int Cost() => base.Cost() * 2;
}
