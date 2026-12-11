namespace AImongUs.Server.Game;

/// <param name="Fallbacks">Answers the AI uses when the LLM is unavailable.</param>
public sealed record WritePrompt(string Text, string[] Fallbacks);

/// <param name="Answers">Accepted answers, already in the form <see cref="Quiz.Normalize"/> produces.</param>
/// <param name="WrongGuesses">Plausible wrong answers for the AI when the LLM is unavailable.</param>
public sealed record QuizQuestion(string Text, string[] Answers, string[] WrongGuesses)
{
    /// <summary>The answer shown to players once the Gallery opens.</summary>
    public string DisplayAnswer => Answers[0];
}

/// <summary>Hard-coded prompts until prompts move to MongoDB.</summary>
public static class Prompts
{
    public static readonly WritePrompt[] Write =
    [
        new("Write a caption for a photo of a cat wearing sunglasses on a skateboard.",
            ["when the vibes are immaculate but the brakes are not", "cat-titude on wheels", "no thoughts just ollie"]),
        new("Finish the rhyme: \"The spaceship was late, the crew couldn't wait...\"",
            ["so they ate all the snacks and called it fate", "they ordered a pizza and it came on a plate", "now we're stuck on mars and it's kinda great"]),
        new("What's the worst thing to say on a first day at a new job?",
            ["so whos in charge of the coffee here", "i usually work from bed tbh", "is it ok if i leave at 3"]),
        new("Describe your perfect Sunday in exactly five words.",
            ["coffee, blanket, sofa, nap, repeat", "sleep in then pancakes obviously", "no alarms no plans no people"]),
        new("Invent a new ice cream flavour and give it a name.",
            ["salted caramel pretzel crunch called the snack attack", "burnt toast and honey. its called breakfast regret", "mango chilli, name: spicy summer"]),
        new("What would your houseplant say about you if it could talk?",
            ["stop forgetting about me for 2 weeks then drowning me", "you talk to me more than your mum", "nice playlist, terrible watering schedule"]),
        new("Write a one-line review of the last meal you ate.",
            ["cereal again. 6/10 would eat standing up again", "leftover pizza, better cold honestly", "toast. it was toast. 7/10"]),
        new("What's a hill you're willing to die on?",
            ["pineapple on pizza is fine actually", "cereal is a soup", "socks with sandals are peak comfort"]),
        new("Give a terrible piece of advice that sounds wise.",
            ["if you're tired just stop being tired", "always reply all", "never check the weather, live a little"]),
        new("Name a band that doesn't exist yet and their hit single.",
            ["the soggy biscuits - 'dunk it all'", "parking ticket parade with their hit 'reverse'", "wifi down - 'buffering heart'"]),
        new("Write a haiku about Monday mornings.",
            ["alarm screams at me / coffee is my only friend / why is it monday", "monday comes again / i did not consent to this / back to bed i go", "inbox overflowing / kettle not boiling fast enough / send help or biscuits"]),
        new("What's the most useless superpower you can think of?",
            ["knowing what time it is without a clock", "turning invisible but only when nobody is looking", "making toast slightly warmer"]),
    ];

    public static readonly string[] Draw =
    [
        "Draw a cat on a skateboard.",
        "Draw your morning routine.",
        "Draw a robot pretending to be human.",
        "Draw the best pizza topping.",
        "Draw a spaceship that's running late.",
        "Draw your dream holiday.",
        "Draw a monster under the bed.",
        "Draw what you had for breakfast.",
        "Draw a superhero with a useless power.",
        "Draw the weather today.",
        "Draw a dog at a job interview.",
        "Draw your favourite animal as a teacher.",
    ];

    public static readonly QuizQuestion[] Quiz =
    [
        new("How many legs does a spider have?", ["8", "eight"], ["6", "10", "12"]),
        new("What is the capital of Australia?", ["canberra"], ["sydney", "melbourne", "perth"]),
        new("Which planet is known as the Red Planet?", ["mars"], ["jupiter", "venus", "mercury"]),
        new("What is the largest ocean on Earth?", ["pacific", "pacific ocean"], ["atlantic", "indian ocean", "arctic"]),
        new("How many minutes are in a day?", ["1440"], ["1400", "1600", "2400"]),
        new("What gas do plants absorb from the air?", ["carbon dioxide", "co2"], ["oxygen", "nitrogen", "hydrogen"]),
        new("In which country did the Olympic Games originate?", ["greece"], ["italy", "rome", "egypt"]),
        new("What is the hardest natural substance?", ["diamond", "diamonds"], ["granite", "steel", "quartz"]),
        new("How many sides does a hexagon have?", ["6", "six"], ["8", "5", "7"]),
        new("Who painted the Mona Lisa?", ["leonardo da vinci", "da vinci", "leonardo"], ["michelangelo", "picasso", "van gogh"]),
        new("What is the smallest prime number?", ["2", "two"], ["1", "3", "0"]),
        new("Which animal is the tallest in the world?", ["giraffe", "giraffes"], ["elephant", "ostrich", "camel"]),
    ];
}
