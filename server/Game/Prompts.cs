namespace AImongUs.Server.Game;

/// <summary>Hard-coded text prompts until prompts move to MongoDB.</summary>
public static class Prompts
{
    public static readonly string[] Text =
    [
        "Write a caption for a photo of a cat wearing sunglasses on a skateboard.",
        "Finish the rhyme: \"The spaceship was late, the crew couldn't wait...\"",
        "What's the worst thing to say on a first day at a new job?",
        "Describe your perfect Sunday in exactly five words.",
        "Invent a new ice cream flavour and give it a name.",
        "What would your houseplant say about you if it could talk?",
        "Write a one-line review of the last meal you ate.",
        "What's a hill you're willing to die on?",
        "Give a terrible piece of advice that sounds wise.",
        "Name a band that doesn't exist yet and their hit single.",
        "Write a haiku about Monday mornings.",
        "What's the most useless superpower you can think of?",
    ];

    /// <summary>Answers the AI uses when the LLM is unavailable. Also handy for test bots.</summary>
    public static readonly IReadOnlyDictionary<string, string[]> Fallbacks = new Dictionary<string, string[]>
    {
        [Text[0]] = ["when the vibes are immaculate but the brakes are not", "cat-titude on wheels", "no thoughts just ollie"],
        [Text[1]] = ["so they ate all the snacks and called it fate", "they ordered a pizza and it came on a plate", "now we're stuck on mars and it's kinda great"],
        [Text[2]] = ["so whos in charge of the coffee here", "i usually work from bed tbh", "is it ok if i leave at 3"],
        [Text[3]] = ["coffee, blanket, sofa, nap, repeat", "sleep in then pancakes obviously", "no alarms no plans no people"],
        [Text[4]] = ["salted caramel pretzel crunch called the snack attack", "burnt toast and honey. its called breakfast regret", "mango chilli, name: spicy summer"],
        [Text[5]] = ["stop forgetting about me for 2 weeks then drowning me", "you talk to me more than your mum", "nice playlist, terrible watering schedule"],
        [Text[6]] = ["cereal again. 6/10 would eat standing up again", "leftover pizza, better cold honestly", "toast. it was toast. 7/10"],
        [Text[7]] = ["pineapple on pizza is fine actually", "cereal is a soup", "socks with sandals are peak comfort"],
        [Text[8]] = ["if you're tired just stop being tired", "always reply all", "never check the weather, live a little"],
        [Text[9]] = ["the soggy biscuits - 'dunk it all'", "parking ticket parade with their hit 'reverse'", "wifi down - 'buffering heart'"],
        [Text[10]] = ["alarm screams at me / coffee is my only friend / why is it monday", "monday comes again / i did not consent to this / back to bed i go", "inbox overflowing / kettle not boiling fast enough / send help or biscuits"],
        [Text[11]] = ["knowing what time it is without a clock", "turning invisible but only when nobody is looking", "making toast slightly warmer"],
    };
}
