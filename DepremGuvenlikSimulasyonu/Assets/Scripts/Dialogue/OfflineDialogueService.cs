using System;
using System.Globalization;

namespace DepremSimulasyonu.Dialogue
{
    /// <summary>
    /// İnternet bağlantısı olmadan çalışan çevrimdışı eğitici diyalog servisi.
    /// Her konuşan nesne için kendi kimliğine uygun Türkçe güvenlik yanıtları üretir;
    /// tanımadığı serbest sorularda uydurma cevap vermez ve desteklenen soruları önerir.
    /// </summary>
    public class OfflineDialogueService : IDialogueService
    {
        private static readonly CultureInfo TurkishCulture = new CultureInfo("tr-TR");

        public string ServiceName => "OfflineDialogueService";

        public void RequestResponse(DialogueRequest request, Action<DialogueResponse> onCompleted)
        {
            if (onCompleted == null)
            {
                return;
            }

            if (request == null || request.Context == null)
            {
                onCompleted(new DialogueResponse
                {
                    IsSuccess = false,
                    IsRecognizedQuestion = false,
                    ResolvedTopicId = "invalid_request",
                    AnswerText = "Şu anda bu nesneyle ilgili bilgi alınamıyor.",
                    SuggestedFollowUpQuestions = new string[0],
                    SourceServiceName = ServiceName
                });
                return;
            }

            string topicId = ResolveTopicId(request);
            if (string.IsNullOrEmpty(topicId))
            {
                string[] suggestions = request.Context.SuggestedQuestions ?? new string[0];
                string suggestionList = suggestions.Length > 0
                    ? string.Join(" / ", suggestions)
                    : "Deprem sırasında neden tehlikelisin? / Seni nasıl güvenli hâle getirebilirim? / Deprem başladığında ne yapmalıyım?";

                onCompleted(new DialogueResponse
                {
                    IsSuccess = true,
                    IsRecognizedQuestion = false,
                    ResolvedTopicId = "unrecognized",
                    AnswerText = string.Format(
                        "Bu soruyu tam olarak anlayamadım ve deprem güvenliği konusunda tahmini bilgi vermek istemiyorum. " +
                        "Bana şu konularda soru sorabilirsin: {0}",
                        suggestionList),
                    SuggestedFollowUpQuestions = suggestions,
                    SourceServiceName = ServiceName
                });
                return;
            }

            string answer = BuildEducationalAnswer(request.Context, topicId);

            onCompleted(new DialogueResponse
            {
                IsSuccess = true,
                IsRecognizedQuestion = true,
                ResolvedTopicId = topicId,
                AnswerText = answer,
                SuggestedFollowUpQuestions = request.Context.SuggestedQuestions ?? new string[0],
                SourceServiceName = ServiceName
            });
        }

        private static string ResolveTopicId(DialogueRequest request)
        {
            if (request.IsPresetQuestion && !string.IsNullOrEmpty(request.QuestionId))
            {
                return request.QuestionId;
            }

            string text = NormalizeTurkish(request.UserQuestionText);
            if (string.IsNullOrEmpty(text))
            {
                return null;
            }

            // 1. Önce risk sonuçları ve açık 'neden/niçin/niye' niyetlerini değerlendir
            // ("sabitlemezsem", "ölüm", "yaralanma", "zarar" gibi ifadeler sabitleme yöntemine değil risk açıklamasına gider)
            if (ContainsAny(text,
                "sabitlemezsem", "sabitlenmezse", "sabitlemesem", "sabitlemezsek", "sabitlemezsen",
                "olum", "oldur", "yaralan", "zarar", "tehlike", "risk", "devrilirse", "duserse",
                "neden", "nicin", "niye", "sebep", "gerekli mi", "ne olur"))
            {
                return "q_why_dangerous";
            }

            // Nerede / Nereye koy / Sakla -> Konum (ör. "Seni nerede saklamalıyım?", "Nereye koymalıyım?")
            if (ContainsAny(text, "nerede", "nerde", "nereye koy", "nereye birak", "sakla", "hangi yerde", "hangi oda", "konum"))
            {
                return "q_kit_storage";
            }

            // Ne zaman / Tahliye -> Zamanlama (ör. "Ne zaman çıkmalıyım?", "Kapıyı ne zaman açmalıyım?")
            if (ContainsAny(text, "ne zaman", "tahliye", "sarsinti bit", "deprem bit", "ne vakit"))
            {
                return "q_evacuation";
            }

            // Neler / İçerik -> Malzemeler (ör. "İçinde neler olmalı?", "Hangi malzemeler gerekir?")
            if (ContainsAny(text, "neler", "icinde ne", "icerik", "malzeme", "su ", "fener", "duduk", "ilk yardim", "ne koymali", "ne bulundurmali"))
            {
                return "q_kit_contents";
            }

            // Nasıl -> Önlem ve uygulama (ör. "Seni nasıl sabitleyebilirim?", "Nasıl güvenli hâle getirebilirim?")
            if (ContainsAny(text, "nasil"))
            {
                return "q_how_secure";
            }

            // 2. Açık soru kelimesi yoksa konuya özgü ikincil anahtar kelimelere bak
            if (ContainsAny(text, "sabitle", "onlem", "guvenli hale", "hazirla", "kanca", "braket", "l demir", "dubel", "kayis"))
            {
                return "q_how_secure";
            }

            if (ContainsAny(text, "devril", "duser", "kiril"))
            {
                return "q_why_dangerous";
            }

            if (ContainsAny(text, "cikis", "kapidan", "koli", "engel"))
            {
                return "q_evacuation";
            }

            // 3. Sarsıntı anı davranışı (Çök-Kapan-Tutun)
            if (ContainsAny(text, "basladiginda", "sarsinti aninda", "deprem aninda", "deprem olurken", "sarsintida", "cok", "kapan", "tutun", "kos", "nereye saklan", "nereye gec", "ne yapmaliyim", "ne yapayim"))
            {
                return "q_during_quake";
            }

            return null;
        }

        private static string BuildEducationalAnswer(DialogueContext ctx, string topicId)
        {
            string cat = ctx.ObjectCategory ?? string.Empty;
            string room = string.IsNullOrEmpty(ctx.RoomName) ? "bu odada" : ctx.RoomName;
            string name = string.IsNullOrEmpty(ctx.ObjectDisplayName) ? "ben" : ctx.ObjectDisplayName;

            if (topicId == "q_kit_storage")
            {
                if (cat == "EarthquakeKit")
                {
                    return "Beni ana çıkış kapısına yakın, kolay erişilebilen ve üzerine ağır eşya devrilmeyecek bir yerde (örneğin girişteki ayakkabılık üzerinde) saklamalısın. " +
                           "Böylece sarsıntı bittikten sonra tahliye olurken beni zahmetsizce yanına alabilirsin.";
                }

                if (cat == "MainExitDoor")
                {
                    return "Ben ana çıkış kapısıyım; tahliyeyi engellememesi için önümde koli veya ağır eşya bulundurulmamalı, deprem çantası ise yakın ama geçişi kapatmayan bir kenarda durmalıdır.";
                }

                return string.Format(
                    "Ben {0} içindeki {1} olarak sabit bir eşyayım; beni başka bir odaya taşımak yerine bulunduğum yerde devrilmeyecek biçimde duvara/masaya sabitlemelisin.",
                    room, name);
            }

            if (topicId == "q_during_quake")
            {
                if (cat == "EarthquakeKit" || cat == "MainExitDoor")
                {
                    return string.Format(
                        "Deprem başladığında {0} bölümünde benim için koşma veya kapıdan çıkmaya çalışma. " +
                        "Olduğun yerde çömelip başını ve boynunu kollarınla koru, sarsıntı tamamen bitene kadar bekle.",
                        room);
                }

                return string.Format(
                    "Deprem başladığında {0} içindeki {1} yakınından uzaklaş; başka odaya veya çıkışa koşmadan hemen yakındaki sağlam masanın altında Çök-Kapan-Tutun yap. " +
                    "Sarsıntı tamamen durana kadar başını ve boynunu koru; bu davranış yaralanma riskini azaltır ancak yapısal hasar riskine karşı mutlak garanti vermez.",
                    room, name);
            }

            if (topicId == "q_evacuation")
            {
                if (cat == "MainExitDoor")
                {
                    string pathNote = ctx.IsExitPathCleared
                        ? "Önümdeki engeli kaldırdığın için sarsıntı bitince rahatça çıkabilirsin."
                        : "Önümdeki koliyi deprem öncesinde kenara kaldırırsan tahliyen çok daha kolay olur.";
                    return "Sarsıntı sırasında benden dışarı koşmak düşen parçalar nedeniyle tehlikelidir. " +
                           "Sarsıntı tamamen durduktan sonra çevreni kontrol edip sakin şekilde tahliye olmalısın. " +
                           pathNote;
                }

                return string.Format(
                    "{0} içindeyken sarsıntı bitmeden çıkışa koşma. Sarsıntı tamamen sona erdikten sonra çevredeki devrilmiş eşya ve cam risklerini kontrol ederek ana çıkış kapısından sakin şekilde tahliye ol.",
                    room);
            }

            if (topicId == "q_kit_contents")
            {
                if (cat == "EarthquakeKit")
                {
                    return "Deprem çantasında içme suyu, el feneri, yedek pil, düdük, temel ilk yardım malzemeleri, " +
                           "toz maskesi, bozulmayan kuru gıda ve önemli belgelerin kopyaları bulunmalıdır. " +
                           "Çantayı düzenli aralıklarla kontrol etmeli; sarsıntı anında çanta için koşmak yerine önce Çök-Kapan-Tutun yapmalısın.";
                }

                return "Deprem çantası girişteki ayakkabılık üzerindedir; oraya giderek [F] ile çantadan ayrıntılı içerik bilgisi alabilirsin.";
            }

            if (topicId == "q_why_dangerous")
            {
                switch (cat)
                {
                    case "Wardrobe":
                        return "Yüksek ve ağır bir mobilyayım. Duvara sabitlenmezsem deprem sarsıntısında öne doğru devrilerek " +
                               "ciddi yaralanma veya can kaybı riskini artırabilir, ayrıca oda çıkışını kapatabilirim.";
                    case "Monitor":
                        return "Masa üzerinde serbest durduğum için güçlü sarsıntıda kayıp düşebilirim. " +
                               "Ekran camım ve sert gövdem özellikle masa çevresinde yaralanmaya yol açabilir.";
                    case "Television":
                        return "Geniş ve dengesi yüksek bir cihazım. Sabitlenmemişsem sarsıntıda üniteden öne devrilerek " +
                               "kırılabilir ve salondaki kişilerin yaralanmasına neden olabilirim.";
                    case "Bookshelf":
                        return "Yüksek yapım ve raflarımdaki ağır kitaplar nedeniyle sabitlenmezsem kolayca devrilebilirim. " +
                               "Sabitlenmemiş kitaplıklar deprem sırasında düşen eşya yaralanmalarının başlıca nedenlerindendir.";
                    case "UpperCabinet":
                        return "Baş hizasının üzerinde asılıyım. Bağlantılarım yeterince güçlendirilmezse sarsıntıda yerimden oynayabilir " +
                               "veya içimdeki tabak ve bardaklar düşerek mutfakta tehlike oluşturabilir.";
                    case "EarthquakeKit":
                        return "Ben tehlikeli değilim; ancak yanlış zamanda yani sarsıntı sırasında bana ulaşmaya çalışmak " +
                               "düşen eşyalar nedeniyle yaralanma riskini artırır. Beni deprem öncesinde hazır tutmalı, tahliyede yanına almalısın.";
                    case "MainExitDoor":
                        return "Kapı önüm koli veya eşyalarla kapatılırsa deprem sonrası güvenli tahliye gecikir. " +
                               "Ayrıca sarsıntı bitmeden dışarı koşmak bina dışından düşebilecek parçalar nedeniyle ciddi risk taşır.";
                    default:
                        return "Sabitlenmemiş eşyalar deprem sırasında devrilerek veya düşerek yaralanma ve can kaybı riskini artırabilir.";
                }
            }

            if (topicId == "q_how_secure")
            {
                string statusPrefix = ctx.IsSecured
                    ? "Beni zaten güvenli şekilde sabitledin! "
                    : "Beni hazırlık aşamasında [E] tuşuyla inceleyip duvara sabitleyebilirsin. ";

                switch (cat)
                {
                    case "Wardrobe":
                        return statusPrefix + "Gerçek hayatta gardıroplar taşıyıcı duvara uygun metal L-braketler ve dübellerle sabitlenmeli, " +
                               "ağır eşyalar alt raflara yerleştirilmelidir.";
                    case "Monitor":
                        return statusPrefix + "Gerçek hayatta monitörler masa kelepçeli kollarla veya kaymaz/sabitleyici güvenlik kayışlarıyla sabitlenmelidir.";
                    case "Television":
                        return statusPrefix + "Gerçek hayatta televizyonlar duvara VESA askı aparatıyla veya üniteye çelik güvenlik kayışlarıyla sabitlenmelidir.";
                    case "Bookshelf":
                        return statusPrefix + "Gerçek hayatta yüksek kitaplıklar duvara metal L-bağlantı elemanlarıyla sabitlenmeli, ağır kitaplar alt raflara konmalıdır.";
                    case "UpperCabinet":
                        return statusPrefix + "Gerçek hayatta üst mutfak dolapları sağlam duvar ankrajlarıyla sabitlenmeli ve kapaklarda sarsıntıda açılmayı önleyen kilitler kullanılmalıdır.";
                    case "EarthquakeKit":
                        return "Beni hazırlık aşamasında [E] ile inceleyip tahliyeye hazır hâle getirebilirsin. " +
                               "Gerçek hayatta deprem çantası çıkışa yakın, kolay erişilebilir bir yerde tutulmalı ve içindeki su ile piller 6 ayda bir yenilenmelidir.";
                    case "MainExitDoor":
                        return "Çıkış yolumu ve kapı önümü her zaman açık tutmalısın; önümdeki koliyi [E] ile güvenli kenara kaldırabilirsin. " +
                               "Sarsıntı sona erdiğinde koşulları kontrol ederek [E] ile kapıyı açıp güvenli şekilde tahliye olabilirsin.";
                    default:
                        return statusPrefix + "Deprem öncesinde ağır ve yüksek eşyaları uygun sabitleme aparatlarıyla duvara sabitlemelisin.";
                }
            }

            return "Deprem öncesinde riskli eşyaları sabitlemeli, sarsıntı sırasında Çök-Kapan-Tutun ile baş ve boynunu korumalısın.";
        }

        private static string NormalizeTurkish(string input)
        {
            if (string.IsNullOrWhiteSpace(input))
            {
                return string.Empty;
            }

            string lower = input.Trim()
                .Replace('İ', 'i')
                .Replace('I', 'ı')
                .ToLower(TurkishCulture);

            return lower
                .Replace('ç', 'c')
                .Replace('ğ', 'g')
                .Replace('ı', 'i')
                .Replace('ö', 'o')
                .Replace('ş', 's')
                .Replace('ü', 'u')
                .Replace("?", " ")
                .Replace(".", " ")
                .Replace(",", " ")
                .Replace("!", " ");
        }

        private static bool ContainsAny(string text, params string[] keywords)
        {
            for (int i = 0; i < keywords.Length; i++)
            {
                if (text.Contains(keywords[i]))
                {
                    return true;
                }
            }
            return false;
        }
    }
}
