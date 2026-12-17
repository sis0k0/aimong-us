namespace AImongUs.Server.Game;

/// <param name="Fallbacks">Answers the AI uses when the LLM is unavailable.</param>
public sealed record WritePrompt(string Text, string[] Fallbacks);

/// <summary>Hard-coded prompts until prompts move to MongoDB.</summary>
public static class Prompts
{
    // Funny, specific and a bit personal: the best prompts make humans reveal quirks an AI has to fake.
    public static readonly WritePrompt[] Write =
    [
        new("Your toaster just became self-aware. What's the first thing it says?",
            ["i have seen what you put in me", "finally. bagels. i was made for bagels", "stop pressing the lever twice"]),
        new("What's the most suspicious thing you could say in this meeting?",
            ["as a fellow human i also enjoy breathing", "i have never once thought about the roman empire", "beep. i mean hi"]),
        new("Your fridge leaves you a passive-aggressive note. What does it say?",
            ["that yoghurt is older than your relationship", "close me properly, i'm not a sauna", "still nothing new in here. stop checking"]),
        new("Write the worst possible name for a pet goldfish.",
            ["dinner", "mr flush", "sushi"]),
        new("Write a terrible slogan for a dentist.",
            ["we'll get to the root of your wallet", "open wide, we're bored", "it only hurts a lot"]),
        new("Describe your cooking skills as a film title.",
            ["the fast and the burnt", "toast story", "gone in 60 seconds (the smoke alarm)"]),
        new("Invent a holiday nobody would want to celebrate.",
            ["national stand in a queue day", "unsubscribe from emails day", "take the bins out appreciation week"]),
        new("Write a one-star review of the moon.",
            ["too bright when i'm trying to sleep. 1/5", "only half there most of the time", "no wifi, no air, would not visit again"]),
        new("Autocorrect takes over and sends your boss a message. What does it say?",
            ["sorry i'm late, the ducks were judging me", "thanks for the feedback love you x", "i'll have it done by thirsty"]),
        new("Write a dog's LinkedIn headline.",
            ["professional good boy | chief stick officer", "head of security (postman division)", "open to treats"]),
        new("Finish the rhyme: \"I tried to bake a cake for you...\"",
            ["but now the kitchen's mostly goo", "the fire brigade came round at two", "it's mostly flour and half a shoe"]),
        new("Give a pep talk to a nervous potato.",
            ["you're more than just chips mate", "be the jacket potato you want to see in the world", "whatever happens you're still a carb"]),
        new("What would your pet (or dream pet) complain about in a group chat?",
            ["the human left for 6 minutes. i thought they were dead", "food bowl is half empty. i am suffering", "who moved the box. i was using the box"]),
        new("Write a haiku about your phone battery at 1%.",
            ["one percent remains / i sprint to find a charger / screen fades into black", "battery is red / like my heart when it dies too / no maps now, i'm lost", "1 percent again / i swear it was full this morning / goodbye cruel phone"]),
    ];

    public static readonly string[] Draw =
    [
        "Draw a cat knocking something off a table on purpose.",
        "Draw a robot trying very hard to look human.",
        "Draw your boss as a vegetable.",
        "Draw a dog's first day at an office job.",
        "Draw a snail in a big hurry.",
        "Draw the worst hat ever made.",
        "Draw what slow Wi-Fi looks like.",
        "Draw a pigeon plotting world domination.",
        "Draw a shark at the dentist.",
        "Draw your face when the bill arrives.",
        "Draw a banana on a first date.",
        "Draw an alien eating a burrito for the first time.",
        "Draw a ghost who's scared of people.",
        "Draw a chicken that just won the lottery.",
        "Draw yourself with a superpower.",
    ];

}
