namespace RagDemo;

/// <summary>
/// A tiny, completely fictional knowledge base about the "Aurora R1" home robot.
///
/// Why fictional? Because the LLM has never seen these facts in its training data.
/// That makes RAG easy to observe: if the model answers correctly, it can ONLY be because
/// we retrieved the right chunk and handed it over as context — not because it "knew" it.
///
/// In a real app these chunks would come from your PDFs / web pages / database, split into
/// passages of a few hundred tokens each ("chunking").
/// </summary>
public static class SampleKnowledge
{
    public record Doc(string Id, string Source, string Text);

    public static IReadOnlyList<Doc> Chunks { get; } =
    [
        new("overview", "product-guide.md",
            "The Aurora R1 is a home assistant robot made by Northwind Robotics. It was released in March 2026. " +
            "It can vacuum floors, answer questions, and act as a mobile video-call screen. It is about the size of a small dog."),

        new("battery", "product-guide.md",
            "The Aurora R1 has a 95 Wh removable battery. A full charge takes about 2 hours and lasts roughly 9 hours of mixed use. " +
            "When the charge drops below 15% the robot automatically returns to its charging dock."),

        new("warranty", "warranty-policy.md",
            "Every Aurora R1 comes with a 2-year limited warranty covering manufacturing defects. " +
            "Customers can extend coverage to 4 years by buying the Aurora Care plan within 30 days of purchase."),

        new("returns", "returns-policy.md",
            "Northwind Robotics offers a 45-day money-back return window on the Aurora R1. " +
            "The robot must be returned in its original packaging. Refunds are processed within 10 business days of receipt."),

        new("pricing", "pricing.md",
            "The Aurora R1 sells for 1,499 USD for the Standard edition and 1,899 USD for the Pro edition. " +
            "The Pro edition adds an extra depth camera and 1 TB of onboard storage."),

        new("connectivity", "product-guide.md",
            "The Aurora R1 connects over Wi-Fi 6 (2.4 GHz and 5 GHz) and Bluetooth 5.3. " +
            "It does NOT support a wired Ethernet connection. Initial setup is done through the Aurora companion app."),

        new("firmware", "product-guide.md",
            "Firmware updates for the Aurora R1 are delivered over the air about once a month. " +
            "Updates install automatically overnight while the robot is docked and charging."),

        new("privacy", "privacy-policy.md",
            "Aurora R1 camera footage is processed on-device by default and is never uploaded unless you enable Cloud Backup. " +
            "Voice recordings are deleted after 30 days. You can wipe all stored data from Settings > Privacy > Erase."),

        new("support-hours", "support.md",
            "Northwind Robotics customer support is available Monday to Friday, 8am to 8pm US Eastern Time, " +
            "and Saturdays 9am to 5pm. Support is closed on Sundays and US public holidays. The support email is help@northwind-robotics.example."),

        new("languages", "product-guide.md",
            "The Aurora R1 voice assistant understands English, Spanish, French, German, and Japanese. " +
            "Additional languages are planned but the assistant only speaks one language at a time, set in the app."),

        new("reset", "troubleshooting.md",
            "To factory-reset an Aurora R1, hold the power button on top of the robot for 15 seconds until the light ring turns red. " +
            "A factory reset erases all settings and stored data and cannot be undone."),

        new("weight", "product-guide.md",
            "The Aurora R1 weighs 4.2 kg and is 38 cm tall. Its wheels can climb thresholds up to 2 cm high, " +
            "but it cannot climb stairs and should not be used on floors above ground level without a safety gate."),

        new("color", "product-guide.md",
            "The Aurora R1 only comes in white or black " ),
    ];
}
