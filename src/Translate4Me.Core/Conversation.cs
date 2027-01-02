namespace Translate4Me.Core;

public sealed record DialogueTurn(string Partner, string PartnerMeaning, Phrase Reply);
public sealed record DialogueScenario(string Id, string Title, string Setting, IReadOnlyList<DialogueTurn> Turns)
{
    public override string ToString() => Title;
}

/// <summary>A scripted role-play, not an open-ended chatbot or a pronunciation assessment.</summary>
public static class DialogueCatalog
{
    private static DialogueTurn Turn(string partner, string gloss, string goal, string answer, string note, params string[] alternatives) =>
        new(partner, gloss, new Phrase("reply", answer, goal, note, alternatives.ToList()));

    private static readonly DialogueScenario[] French =
    [
        new("meeting", "Meet someone", "You meet a new acquaintance at a language course.",
        [
            Turn("Bonjour ! Comment allez-vous ?", "Hello! How are you?", "Say you are well, thank them and ask how they are.",
                "Je vais bien, merci. Et vous ?", "Use vous in a polite introduction.", "Ça va bien, merci. Et vous ?", "Très bien, merci. Et vous ?"),
            Turn("Très bien, merci. Comment vous appelez-vous ?", "Very well, thanks. What's your name?", "Introduce yourself as Alex.",
                "Je m'appelle Alex.", "Je m'appelle literally means I call myself.", "Moi, c'est Alex."),
            Turn("Enchanté. Vous habitez ici ?", "Nice to meet you. Do you live here?", "Say yes, you live here.",
                "Oui, j'habite ici.", "J'habite contracts je before the vowel sound."),
            Turn("À bientôt !", "See you soon!", "Say goodbye and see you soon.",
                "Au revoir, à bientôt !", "À bientôt is a friendly way to end the conversation.", "À bientôt, au revoir !")
        ]),
        new("coffee", "At a café", "Order something politely, ask the price and pay.",
        [
            Turn("Bonjour, qu'est-ce que vous prenez ?", "Hello, what will you have?", "Ask for a coffee, please.",
                "Un café, s'il vous plaît.", "Un café is masculine. S'il vous plaît is polite.", "Je voudrais un café, s'il vous plaît."),
            Turn("Avec du lait ?", "With milk?", "Say no, without milk, thank you.",
                "Non, sans lait, merci.", "Sans means without.", "Non merci, sans lait."),
            Turn("Voilà votre café.", "Here is your coffee.", "Thank them and ask how much it costs.",
                "Merci. C'est combien ?", "Combien asks about quantity or price.", "Merci. Ça coûte combien ?", "Merci. Combien ça coûte ?"),
            Turn("Trois euros. Vous payez par carte ?", "Three euros. Are you paying by card?", "Say yes, by card please.",
                "Oui, par carte, s'il vous plaît.", "Par carte means by card.", "Oui, je paie par carte.")
        ]),
        new("station", "Find the station", "Ask a passer-by for help finding a train station.",
        [
            Turn("Bonjour, je peux vous aider ?", "Hello, can I help you?", "Ask where the train station is.",
                "Où est la gare ?", "La gare is the train station.", "Excusez-moi, où est la gare ?", "Où se trouve la gare ?"),
            Turn("La gare est tout droit, puis à gauche.", "The station is straight ahead, then left.", "Ask if it is far.",
                "C'est loin ?", "Loin means far.", "Est-ce que c'est loin ?"),
            Turn("Non, à cinq minutes à pied.", "No, five minutes on foot.", "Ask them to repeat more slowly, please.",
                "Pouvez-vous répéter plus lentement, s'il vous plaît ?", "Plus lentement means more slowly.",
                "Vous pouvez répéter plus lentement, s'il vous plaît ?"),
            Turn("Bien sûr. Tout droit, puis à gauche.", "Of course. Straight ahead, then left.", "Thank them very much.",
                "Merci beaucoup.", "Beaucoup intensifies merci.", "Je vous remercie beaucoup.")
        ])
    ];

    private static readonly DialogueScenario[] Mandarin =
    [
        new("meeting", "Meet someone", "You meet a new acquaintance at a language course.",
        [
            Turn("你好！你好吗？", "Hello! How are you?", "Say you are well, thank them and ask how they are.",
                "我很好，谢谢。你呢？", "Wǒ hěn hǎo, xièxie. Nǐ ne? · 呢 returns the question.", "我很好，谢谢你。你呢？"),
            Turn("我也很好。你叫什么名字？", "I'm well too. What's your name?", "Introduce yourself as Alex.",
                "我叫Alex。", "Wǒ jiào Alex. · 叫 introduces a name.", "我的名字是Alex。"),
            Turn("很高兴认识你。你住在这里吗？", "Nice to meet you. Do you live here?", "Say yes, you live here.",
                "是的，我住在这里。", "Shì de, wǒ zhù zài zhèlǐ. · 在 marks the location.", "对，我住在这里。", "我住在这里。"),
            Turn("明天见！", "See you tomorrow!", "Say see you tomorrow.",
                "明天见！", "Míngtiān jiàn! · literally tomorrow see.")
        ]),
        new("coffee", "At a café", "Order a drink politely, ask the price and pay.",
        [
            Turn("您好，您想喝什么？", "Hello, what would you like to drink?", "Ask for one cup of coffee, please.",
                "请给我一杯咖啡。", "Qǐng gěi wǒ yì bēi kāfēi. · 杯 is the measure word for a cup.", "我想要一杯咖啡。", "我要一杯咖啡，谢谢。"),
            Turn("要加牛奶吗？", "Would you like milk added?", "Say no milk, thank you.",
                "不要牛奶，谢谢。", "Bú yào niúnǎi, xièxie. · 不要 means don't want.", "不用加牛奶，谢谢。", "不加牛奶，谢谢。"),
            Turn("您的咖啡。", "Your coffee.", "Thank them and ask how much it costs.",
                "谢谢。多少钱？", "Xièxie. Duōshao qián? · asks how much money.", "谢谢。这个多少钱？"),
            Turn("二十元。您怎么付款？", "Twenty yuan. How will you pay?", "Say you want to pay by card.",
                "我想刷卡。", "Wǒ xiǎng shuākǎ. · 刷卡 means pay by card.", "我刷卡。", "我要刷卡。")
        ]),
        new("station", "Find the station", "Ask a passer-by for help finding a train station.",
        [
            Turn("你好，需要帮忙吗？", "Hello, do you need help?", "Ask where the train station is.",
                "请问，火车站在哪里？", "Qǐngwèn, huǒchēzhàn zài nǎlǐ? · 请问 politely introduces a question.", "火车站在哪里？", "请问，火车站在哪儿？", "火车站在哪儿？"),
            Turn("一直走，然后左转。", "Keep going straight, then turn left.", "Ask if it is far.",
                "远吗？", "Yuǎn ma? · 吗 makes a yes/no question.", "很远吗？", "离这里远吗？"),
            Turn("不远，走路五分钟。", "Not far, five minutes on foot.", "Ask them to say it again more slowly.",
                "请慢一点再说一遍。", "Qǐng màn yìdiǎn zài shuō yí biàn. · 再说一遍 means say it again.",
                "请再慢一点说一遍。", "请再说一遍，说慢一点。"),
            Turn("好的。一直走，然后左转。", "OK. Straight ahead, then turn left.", "Thank them very much.",
                "非常感谢。", "Fēicháng gǎnxiè. · 非常 means very.", "非常感谢你。", "太谢谢你了。", "谢谢您！")
        ])
    ];

    public static IReadOnlyList<DialogueScenario> ForCulture(string culture) =>
        culture.StartsWith("fr", StringComparison.OrdinalIgnoreCase) ? French :
        culture.StartsWith("zh", StringComparison.OrdinalIgnoreCase) ? Mandarin : [];
}

public sealed class DialogueSession(DialogueScenario scenario, string culture)
{
    public DialogueScenario Scenario { get; } = scenario.Turns.Count > 0 ? scenario : throw new ArgumentException("Empty scenario.");
    public int Index { get; private set; }
    public DialogueTurn? Current => Completed ? null : Scenario.Turns[Index];
    public bool Completed => Index == Scenario.Turns.Count;
    public bool Resolved { get; private set; }
    public int FirstTryCorrect { get; private set; }
    private bool _attempted;

    // Use exact taught variants after normalizing punctuation/spacing. A missed
    // variant may be valid natural language; this is not a semantic conversation test.
    public bool Submit(string reply)
    {
        if (Current is not { } turn || Resolved || string.IsNullOrWhiteSpace(reply)) return false;
        bool matches = culture.StartsWith("zh", StringComparison.OrdinalIgnoreCase)
            ? TranscriptComparer.Compare(turn.Reply, reply, culture).IsMatch
            : AnswerChecker.IsCorrect(reply, turn.Reply);
        if (matches)
        {
            if (!_attempted) FirstTryCorrect++;
            Resolved = true;
        }
        _attempted = true;
        return matches;
    }

    public void Reveal()
    {
        if (!Completed) { _attempted = true; Resolved = true; }
    }

    public bool Advance()
    {
        if (!Resolved || Completed) return false;
        Index++;
        _attempted = false;
        Resolved = false;
        return true;
    }
}

public sealed class ConversationHistory
{
    public int Sessions { get; set; }
    public int LastCorrect { get; set; }
    public int LastTotal { get; set; }
    public int BestCorrect { get; set; }
    public int BestTotal { get; set; }
    public DateTimeOffset LastCompletedUtc { get; set; }

    public bool IsValid() => Sessions >= 0 &&
        LastCorrect >= 0 && LastCorrect <= LastTotal && BestCorrect >= 0 && BestCorrect <= BestTotal &&
        (Sessions == 0 ? LastTotal == 0 && BestTotal == 0 : LastTotal > 0 && BestTotal > 0);

    public void Record(DialogueSession session, DateTimeOffset now)
    {
        if (!session.Completed) throw new InvalidOperationException("Finish all turns before recording a session.");
        Sessions++;
        LastCorrect = session.FirstTryCorrect;
        LastTotal = session.Scenario.Turns.Count;
        LastCompletedUtc = now.ToUniversalTime();
        if (BestTotal == 0 || (long)LastCorrect * BestTotal > (long)BestCorrect * LastTotal)
        {
            BestCorrect = LastCorrect;
            BestTotal = LastTotal;
        }
    }
}
