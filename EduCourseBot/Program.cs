using Telegram.Bot;
using Telegram.Bot.Exceptions;
using Telegram.Bot.Polling;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;
using Telegram.Bot.Types.ReplyMarkups;

var BOT_TOKEN = "8873397876:AAEUmXp2jrm8z5q-1lnZ-rgcX0wEjqZHjCE";
var CHANNEL_ID = "@your_leads_channel";
var SOXTA_TOLOV_REJIMI = true;

var bot = new TelegramBotClient(BOT_TOKEN);

var userState = new Dictionary<long, string>();
var userLeads = new Dictionary<long, LeadInfo>();

var promoCodes = new Dictionary<string, int>
{
    ["EDU10"] = 10,
    ["COURSE20"] = 20,
    ["VIP50"] = 50,
};

var courses = new List<Course>
{
    new(1, ".NET Backend", "💻", 1_200_000, "4 oy", "80+ video",
        "C#, ASP.NET Core, Entity Framework, SQL Server, REST API, Docker",
        "videos/dotnet_lesson1.mp4",
        "https://payme.uz/dotnet"),

    new(2, "Flutter", "📱", 1_000_000, "3 oy", "60+ video",
        "Dart, Flutter Widgets, State Management, Firebase, App deployment",
        "videos/flutter_lesson1.mp4",
        "https://payme.uz/flutter"),

    new(3, "UI/UX Design", "🎨", 800_000, "2 oy", "40+ video",
        "Figma, User Research, Wireframing, Prototyping, Design Systems",
        "videos/uiux_lesson1.mp4",
        "https://payme.uz/uiux"),

    new(4, "AI & Python", "🤖", 1_400_000, "5 oy", "100+ video",
        "Python, Machine Learning, Deep Learning, ChatGPT API, LangChain",
        "videos/ai_lesson1.mp4",
        "https://payme.uz/ai"),
};

using var cts = new CancellationTokenSource();
bot.StartReceiving(
    HandleUpdateAsync,
    HandleErrorAsync,
    new ReceiverOptions { AllowedUpdates = Array.Empty<UpdateType>() },
    cts.Token
);

Console.WriteLine("Edu Course Bot ishga tushdi. Enter bosib to'xtatasiz.");
Console.WriteLine($"SOXTA TO'LOV REJIMI: {(SOXTA_TOLOV_REJIMI ? "YONIQ" : "O'CHIQ")}");
Console.ReadLine();
cts.Cancel();

async Task HandleUpdateAsync(ITelegramBotClient bot, Update update, CancellationToken ct)
{
    if (update.Type == UpdateType.Message && update.Message is { } msg)
        await HandleMessage(bot, msg, ct);
    else if (update.Type == UpdateType.CallbackQuery && update.CallbackQuery is { } cb)
        await HandleCallback(bot, cb, ct);
}

async Task HandleMessage(ITelegramBotClient bot, Message msg, CancellationToken ct)
{
    var chatId = msg.Chat.Id;
    var text = msg.Text ?? "";

    if (text == "/start")
    {
        userState.Remove(chatId);
        userLeads.Remove(chatId);
        await SendMainMenu(chatId, msg.From?.FirstName ?? "Do'st", ct);
        return;
    }

    switch (text)
    {
        case "📚 Kurslar":
            await SendCourseList(chatId, ct);
            return;

        case "☎️ Operator":
            await bot.SendMessage(
                chatId,
                "☎️ *Operator bilan bog'lanish*\n\n📱 Telegram: @operator_username\n📞 Tel: +998 90 000 00 00\n🕐 Ish vaqti: 09:00 – 21:00",
                parseMode: ParseMode.Markdown,
                cancellationToken: ct);
            return;

        case "🎁 Promo kod":
            userState[chatId] = "awaiting_promo_check";
            await bot.SendMessage(
                chatId,
                "🎁 Promo kodingizni yuboring:",
                replyMarkup: new ReplyKeyboardRemove(),
                cancellationToken: ct);
            return;

        case "📊 Haqimizda":
            await bot.SendMessage(
                chatId,
                "🎓 *IT Academy*\n\n" +
                "✅ 2019 yildan beri faoliyat\n" +
                "👨‍🎓 5000+ bitiruvchi\n" +
                "💼 90% ish bilan ta'minlash\n" +
                "📜 Sertifikat beriladi\n" +
                "🌐 Online va offline formatlar",
                parseMode: ParseMode.Markdown,
                cancellationToken: ct);
            return;
    }

    if (userState.TryGetValue(chatId, out var state) && state == "awaiting_promo_check")
    {
        var code = text.Trim().ToUpper();
        if (promoCodes.TryGetValue(code, out var disc))
        {
            await bot.SendMessage(
                chatId,
                $"✅ *Promo kod tasdiqlandi!*\n\n🎁 Chegirma: *{disc}%*\n\nKurs sotib olishda bu kodni ishlating.",
                parseMode: ParseMode.Markdown,
                cancellationToken: ct);
        }
        else
        {
            await bot.SendMessage(chatId, "❌ Noto'g'ri promo kod.", cancellationToken: ct);
        }

        userState.Remove(chatId);
        await SendMainMenu(chatId, "", ct, showGreeting: false);
        return;
    }

    if (userState.TryGetValue(chatId, out state) && state == "awaiting_name")
    {
        userLeads.TryAdd(chatId, new LeadInfo());
        userLeads[chatId].Name = text;
        userState[chatId] = "awaiting_phone";

        var phoneKb = new ReplyKeyboardMarkup(new[]
        {
            new KeyboardButton[] { KeyboardButton.WithRequestContact("📞 Raqamimni yuborish") }
        })
        {
            ResizeKeyboard = true,
            OneTimeKeyboard = true
        };

        await bot.SendMessage(
            chatId,
            "📞 Telefon raqamingizni yuboring:",
            replyMarkup: phoneKb,
            cancellationToken: ct);
        return;
    }

    if (userState.TryGetValue(chatId, out state) && state == "awaiting_phone")
    {
        var phone = msg.Contact?.PhoneNumber ?? text;
        if (!phone.StartsWith("+"))
            phone = "+" + phone;

        userLeads.TryAdd(chatId, new LeadInfo());
        userLeads[chatId].Phone = phone;
        userState[chatId] = "awaiting_promo";

        var skipKb = new InlineKeyboardMarkup(new[]
        {
            new[] { InlineKeyboardButton.WithCallbackData("⏭ Promo kodsiz davom etish", "skip_promo") }
        });

        await bot.SendMessage(
            chatId,
            "🎁 Promo kodingiz bormi? Yuboring!\n\nYo'q bo'lsa pastdagi tugmani bosing:",
            replyMarkup: skipKb,
            cancellationToken: ct);
        return;
    }

    if (userState.TryGetValue(chatId, out state) && state == "awaiting_promo")
    {
        var code = text.Trim().ToUpper();
        if (promoCodes.TryGetValue(code, out var disc))
        {
            userLeads.TryAdd(chatId, new LeadInfo());
            userLeads[chatId].PromoCode = code;
            userLeads[chatId].PromoDiscount = disc;

            await bot.SendMessage(
                chatId,
                $"✅ Promo kod qabul qilindi! *{disc}% chegirma* 🎉",
                parseMode: ParseMode.Markdown,
                replyMarkup: new ReplyKeyboardRemove(),
                cancellationToken: ct);
        }
        else
        {
            await bot.SendMessage(chatId, "❌ Noto'g'ri promo kod. Davom etilmoqda...", cancellationToken: ct);
        }

        userState.Remove(chatId);
        await SendPaymentInfo(chatId, ct);
        return;
    }
}

async Task HandleCallback(ITelegramBotClient bot, CallbackQuery cb, CancellationToken ct)
{
    var chatId = cb.Message!.Chat.Id;
    var data = cb.Data ?? "";

    if (data.StartsWith("course:"))
    {
        await bot.AnswerCallbackQuery(cb.Id, cancellationToken: ct);
        var id = int.Parse(data[7..]);
        await SendCourseDetail(chatId, id, ct);
        return;
    }

    if (data.StartsWith("demo:"))
    {
        await bot.AnswerCallbackQuery(cb.Id, "🎬 Demo dars yuklanmoqda...", cancellationToken: ct);
        var id = int.Parse(data[5..]);
        var course = courses.FirstOrDefault(c => c.Id == id);
        if (course == null) return;

        try
        {
            using var videoStream = File.OpenRead(course.VideoPath);
            await bot.SendVideo(
                chatId,
                InputFile.FromStream(videoStream, Path.GetFileName(course.VideoPath)),
                caption: $"🎬 *{course.Emoji} {course.Name}* — 1-dars bepul\n\n📚 Kirish va boshlang'ich qism\n\n✨ Qolgan darslar faqat to'lovdan keyin ochiladi.",
                parseMode: ParseMode.Markdown,
                supportsStreaming: true,
                cancellationToken: ct);
        }
        catch (Exception ex)
        {
            await bot.SendMessage(
                chatId,
                $"❌ Video yuklanmadi: {ex.Message}\n\n🎬 *{course.Name}* — 1-dars bepul\n\n1-dars: Kirish va boshlang'ich qism\n\nQolgan darslar faqat to'lovdan keyin ochiladi.",
                parseMode: ParseMode.Markdown,
                cancellationToken: ct);
        }

        return;
    }

    if (data.StartsWith("buy:"))
    {
        await bot.AnswerCallbackQuery(cb.Id, cancellationToken: ct);
        var id = int.Parse(data[4..]);
        var course = courses.FirstOrDefault(c => c.Id == id);
        if (course == null) return;

        userLeads.TryAdd(chatId, new LeadInfo());
        userLeads[chatId].CourseId = course.Id;
        userLeads[chatId].CourseName = course.Name;
        userState[chatId] = "awaiting_name";

        await bot.SendMessage(
            chatId,
            $"✅ *{course.Emoji} {course.Name}* kursini tanladingiz!\n\nIsm-familiyangizni yuboring:",
            parseMode: ParseMode.Markdown,
            replyMarkup: new ReplyKeyboardRemove(),
            cancellationToken: ct);
        return;
    }

    if (data.StartsWith("operator:"))
    {
        await bot.AnswerCallbackQuery(cb.Id, cancellationToken: ct);
        var id = int.Parse(data[9..]);
        var course = courses.FirstOrDefault(c => c.Id == id);

        await bot.SendMessage(
            chatId,
            $"☎️ *Operator bilan bog'lanish*\n\nKurs: {course?.Name ?? ""}\n\n📱 @operator_username ga yozing yoki\n📞 +998 90 000 00 00 ga qo'ng'iroq qiling.",
            parseMode: ParseMode.Markdown,
            cancellationToken: ct);
        return;
    }

    if (data == "back_courses")
    {
        await bot.AnswerCallbackQuery(cb.Id, cancellationToken: ct);
        await SendCourseList(chatId, ct, editMessageId: cb.Message.MessageId);
        return;
    }

    if (data == "skip_promo")
    {
        await bot.AnswerCallbackQuery(cb.Id, cancellationToken: ct);
        userState.Remove(chatId);
        await SendPaymentInfo(chatId, ct);
        return;
    }

    if (data == "paid")
    {
        await bot.AnswerCallbackQuery(cb.Id, cancellationToken: ct);

        if (!userLeads.TryGetValue(chatId, out var lead))
        {
            await bot.SendMessage(chatId, "❌ Buyurtma topilmadi. Qaytadan kurs tanlang.", cancellationToken: ct);
            return;
        }

        var course = courses.FirstOrDefault(c => c.Id == lead.CourseId);
        if (course == null)
        {
            await bot.SendMessage(chatId, "❌ Kurs topilmadi.", cancellationToken: ct);
            return;
        }

        if (SOXTA_TOLOV_REJIMI)
        {
            await SendLeadToChannel(chatId, lead, ct, isTest: true);

            await bot.SendMessage(
                chatId,
                $"✅ *To'lov qabul qilindi!* (Test rejimi)\n\n" +
                $"🎬 *{course.Emoji} {course.Name}* — Barcha darslar ochildi!\n\n" +
                $"📚 80+ video darslar endi sizga mavjud\n" +
                $"📜 Sertifikat olish imkoniyati\n" +
                $"💼 Ishga joylashishda yordam",
                parseMode: ParseMode.Markdown,
                replyMarkup: new ReplyKeyboardMarkup(new[]
                {
                    new KeyboardButton[] { "📚 Kurslar", "☎️ Operator" },
                    new KeyboardButton[] { "🎁 Promo kod", "📊 Haqimizda" },
                })
                {
                    ResizeKeyboard = true
                },
                cancellationToken: ct);
        }
        else
        {
            await bot.SendMessage(
                chatId,
                "📸 To'lov chekini (screenshot) yuboring:",
                replyMarkup: new ReplyKeyboardRemove(),
                cancellationToken: ct);

            await SendLeadToChannel(chatId, lead, ct, isTest: false);
        }

        userState.Remove(chatId);
        return;
    }
}

async Task SendMainMenu(long chatId, string name, CancellationToken ct, bool showGreeting = true)
{
    var kb = new ReplyKeyboardMarkup(new[]
    {
        new KeyboardButton[] { "📚 Kurslar", "☎️ Operator" },
        new KeyboardButton[] { "🎁 Promo kod", "📊 Haqimizda" },
    })
    {
        ResizeKeyboard = true
    };

    var greeting = showGreeting
        ? $"Assalomu alaykum, *{name}* 👋\n\n🎓 *IT Academy*ga xush kelibsiz!\n\nO'z karyerangizni bugun boshlang.\n\n"
        : "";

    await bot.SendMessage(
        chatId,
        greeting + "Quyidagi bo'limlardan birini tanlang:",
        parseMode: ParseMode.Markdown,
        replyMarkup: kb,
        cancellationToken: ct);
}

async Task SendCourseList(long chatId, CancellationToken ct, int? editMessageId = null)
{
    var rows = courses
        .Select(c => new[]
        {
            InlineKeyboardButton.WithCallbackData(
                $"{c.Emoji} {c.Name}  —  {c.Price:N0} so'm",
                $"course:{c.Id}")
        })
        .ToArray();

    var markup = new InlineKeyboardMarkup(rows);
    var text = "📚 *Kurslar katalogi*\n\nBatafsil ma'lumot uchun kursga bosing:";

    if (editMessageId.HasValue)
    {
        await bot.EditMessageText(
            chatId,
            editMessageId.Value,
            text,
            parseMode: ParseMode.Markdown,
            replyMarkup: markup,
            cancellationToken: ct);
    }
    else
    {
        await bot.SendMessage(
            chatId,
            text,
            parseMode: ParseMode.Markdown,
            replyMarkup: markup,
            cancellationToken: ct);
    }
}

async Task SendCourseDetail(long chatId, int courseId, CancellationToken ct)
{
    var c = courses.FirstOrDefault(x => x.Id == courseId);
    if (c == null) return;

    var text =
        $"{c.Emoji} *{c.Name}*\n\n" +
        $"⏳ Davomiyligi: *{c.Duration}*\n" +
        $"🎥 Darslar: *{c.LessonCount}*\n" +
        $"📜 Sertifikat beriladi\n" +
        $"📋 Dastur: _{c.Syllabus}_\n\n" +
        $"💰 Narxi: *{c.Price:N0} so'm*\n\n" +
        $"ℹ️ 1-dars bepul, qolganlari to'lovdan keyin ochiladi.";

    var markup = new InlineKeyboardMarkup(new[]
    {
        new[] { InlineKeyboardButton.WithCallbackData("🎬 1-darsni ko'rish", $"demo:{c.Id}") },
        new[] { InlineKeyboardButton.WithCallbackData("💳 Sotib olish", $"buy:{c.Id}") },
        new[] { InlineKeyboardButton.WithCallbackData("☎️ Operator", $"operator:{c.Id}") },
        new[] { InlineKeyboardButton.WithCallbackData("⬅️ Orqaga", "back_courses") },
    });

    await bot.SendMessage(
        chatId,
        text,
        parseMode: ParseMode.Markdown,
        replyMarkup: markup,
        cancellationToken: ct);
}

async Task SendPaymentInfo(long chatId, CancellationToken ct)
{
    if (!userLeads.TryGetValue(chatId, out var lead)) return;

    var course = courses.FirstOrDefault(c => c.Id == lead.CourseId);
    if (course == null) return;

    var price = course.Price;
    var discount = lead.PromoDiscount;
    var final = price - (price * discount / 100);

    var promoLine = discount > 0
        ? $"🎁 Promo: *{lead.PromoCode}* (-{discount}%)\n"
        : "";

    var testBadge = SOXTA_TOLOV_REJIMI ? "\n\n🔧 *TEST REJIMI: Chek shart emas*" : "";

    var markup = new InlineKeyboardMarkup(new[]
    {
        new[] { InlineKeyboardButton.WithUrl("💳 Click orqali to'lash", course.PaymentLink) },
        new[] { InlineKeyboardButton.WithCallbackData("✅ To'lov qildim", "paid") },
    });

    await bot.SendMessage(
        chatId,
        $"💳 *To'lov ma'lumotlari*\n\n" +
        $"📘 Kurs: *{course.Name}*\n" +
        $"💰 Narxi: {price:N0} so'm\n" +
        $"{promoLine}" +
        $"💵 *To'lov summasi: {final:N0} so'm*{testBadge}\n\n" +
        "To'lov qilgandan keyin *\"✅ To'lov qildim\"* tugmasini bosing.",
        parseMode: ParseMode.Markdown,
        replyMarkup: markup,
        cancellationToken: ct);
}

async Task SendLeadToChannel(long chatId, LeadInfo lead, CancellationToken ct, bool isTest = false)
{
    var course = courses.FirstOrDefault(c => c.Id == lead.CourseId);
    var price = course?.Price ?? 0;
    var discount = lead.PromoDiscount;
    var final = price - (price * discount / 100);

    var promoLine = discount > 0
        ? $"🎁 Promo: *{lead.PromoCode}* (-{discount}%)\n"
        : "";

    var testTag = isTest ? "\n\n🔧 *TEST (soxta to'lov)*" : "";

    var channelText =
        $"🔥 *Yangi lead!*{testTag}\n\n" +
        $"👤 Ism: {lead.Name}\n" +
        $"📞 Telefon: {lead.Phone}\n" +
        $"📚 Kurs: {course?.Emoji} {lead.CourseName}\n" +
        $"{promoLine}" +
        $"💳 *Summa: {final:N0} so'm*\n\n" +
        $"🔗 Telegram ID: {chatId}";

    await bot.SendMessage(
        CHANNEL_ID,
        channelText,
        parseMode: ParseMode.Markdown,
        cancellationToken: ct);
}

Task HandleErrorAsync(ITelegramBotClient bot, Exception ex, HandleErrorSource src, CancellationToken ct)
{
    Console.WriteLine(ex is ApiRequestException api
        ? $"Telegram xatosi [{api.ErrorCode}]: {api.Message}"
        : ex.ToString());

    return Task.CompletedTask;
}

record Course(
    int Id,
    string Name,
    string Emoji,
    int Price,
    string Duration,
    string LessonCount,
    string Syllabus,
    string VideoPath,
    string PaymentLink
);

class LeadInfo
{
    public string Name { get; set; } = "";
    public string Phone { get; set; } = "";
    public int CourseId { get; set; }
    public string CourseName { get; set; } = "";
    public string PromoCode { get; set; } = "";
    public int PromoDiscount { get; set; } = 0;
}