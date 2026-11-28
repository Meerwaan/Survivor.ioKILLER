using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace Survivor
{
    /// <summary>
    /// What the commentator's French voice (Windows' Julie, Paul, Hortense) should read, so it sounds like a person and
    /// not like a screen reader (Docs/ModeLive.md 21). Two entry points, both pure, fast and never throwing:
    ///
    /// <see cref="Name"/>: a viewer's (already moderated) name as a host would say it. The voice read "yanis2k8" as
    /// "yanis 2 k 8", "ilyes_ttv" as "ilyes t t v", "max_off" as "max off": gamer tags (ttv, tv, fr, off, yt, xx...)
    /// and digit-letter noise are dropped, a short number stays ("zoe92" → "Zoé 92"), long ones go, "maaaax" is "Max",
    /// ALL CAPS is lowered (else it is spelled), leetspeak is undone ("d4rk" → "dark"), and common first names get
    /// their accents or a phonetic spelling ("yanis" → "Yaniss": the voice would drop the final s).
    ///
    /// <see cref="Phrase"/>: the whole line, just before it is spoken. Game and English words the voice says badly are
    /// respelled the French way ("chat" → "tchate", "live" → "laïve", "likez" → "laïkez", "follow" → "folo",
    /// "fan club" → "fane cleub", "K.O." → "kao"), "1 manche" → "une manche", ALL CAPS words lowered.
    ///
    /// Respellings are plain text on purpose (not SSML &lt;sub&gt;): they cannot break the engine's XML and work with
    /// any voice. Keys are lower case; a capital at the start of the word is kept.
    /// </summary>
    public static class LiveSpeech
    {
        // ---------- Names ----------

        /// <summary>Gamer tags around a name: dropped when the name has something else.</summary>
        static readonly HashSet<string> Noise = new()
        {
            "ttv", "tv", "yt", "ytb", "fr", "off", "offi", "offic", "officiel", "officielle", "official", "oficial", "officel",
            "gaming", "gamer", "gamers", "gg", "live", "tiktok", "tik", "tok", "tt", "twitch", "youtube",
            "stream", "streamer", "xx", "xxx", "real", "the", "iam", "its", "insta", "ig", "snap", "fn", "tkt",
        };

        /// <summary>Glued at the end of a name ("emmatv", "manonfr"): split off, then dropped as noise.</summary>
        static readonly string[] GluedSuffixes = { "officiel", "official", "gaming", "tiktok", "live", "ttv", "off", "tv", "yt", "fr" };

        /// <summary>First names and words of names: the accents the chat leaves out, or a spelling the voice gets right.</summary>
        static readonly Dictionary<string, string> NameWords = new()
        {
            // Accents.
            { "zoe", "Zoé" }, { "lea", "Léa" }, { "chloe", "Chloé" }, { "noe", "Noé" }, { "theo", "Théo" }, { "leo", "Léo" },
            { "mael", "Maël" }, { "maelle", "Maëlle" }, { "raphael", "Raphaël" }, { "ines", "Inès" }, { "elodie", "Élodie" },
            { "anais", "Anaïs" }, { "noemie", "Noémie" }, { "jeremy", "Jérémy" }, { "kevin", "Kévin" }, { "celia", "Célia" },
            { "remi", "Rémi" }, { "melanie", "Mélanie" }, { "emilie", "Émilie" }, { "elise", "Élise" }, { "lena", "Léna" },
            { "clement", "Clément" }, { "matheo", "Mathéo" }, { "timeo", "Timéo" }, { "joel", "Joël" }, { "gael", "Gaël" },
            { "ismael", "Ismaël" }, { "nael", "Naël" }, { "eloise", "Éloïse" }, { "helene", "Hélène" }, { "jerome", "Jérôme" },
            { "frederic", "Frédéric" }, { "cedric", "Cédric" }, { "valerie", "Valérie" }, { "amelie", "Amélie" },
            { "oceane", "Océane" }, { "eva", "Éva" }, { "ethan", "Éthane" }, { "elena", "Éléna" },
            // A final s that must be heard, or letters read the English way.
            { "yanis", "Yaniss" }, { "anis", "Aniss" }, { "ilyes", "Iliesse" }, { "ilies", "Iliesse" }, { "ilyas", "Iliass" },
            { "anas", "Anass" }, { "younes", "Youness" }, { "idris", "Idriss" }, { "michael", "Mikaël" },
            { "mickael", "Mikaël" }, { "jordan", "Jordane" }, { "dylan", "Dilane" }, { "ryan", "Raïane" }, { "bryan", "Braïane" },
            { "steven", "Stivène" }, { "noah", "Noa" }, { "kylian", "Kilianne" }, { "aymen", "Aïmène" }, { "wassim", "Wassime" },
            { "mathis", "Matisse" }, { "mattis", "Matisse" }, { "jonas", "Jonass" }, { "elias", "Éliass" },
            { "ilias", "Iliass" }, { "tobias", "Tobiass" }, { "boris", "Boriss" }, { "iris", "Iriss" }, { "agnes", "Agnès" },
            { "yannis", "Yanniss" }, { "lyes", "Liesse" }, { "maelys", "Maélisse" }, { "noob", "Noube" },
            { "user", "Youzeur" }, { "dj", "Didji" },
            // English words people put in their names.
            { "boy", "Boï" }, { "girl", "Gueurl" }, { "king", "Kinngue" }, { "queen", "Couine" }, { "killer", "Kileur" },
            { "sniper", "Snaïpeur" }, { "shadow", "Chado" }, { "ghost", "Gausst" }, { "wolf", "Woulf" }, { "crazy", "Crézi" },
            { "team", "Tim" }, { "master", "Mastère" }, { "mister", "Mistère" }, { "baby", "Bébi" }, { "black", "Blak" },
            { "white", "Ouaïte" }, { "fire", "Faïeur" }, { "ice", "Aïce" }, { "night", "Naïte" }, { "light", "Laïte" },
            { "love", "Leuv" }, { "cute", "Kioute" }, { "angel", "Èndjel" }, { "player", "Pléyeur" }, { "legend", "Lédjende" },
            { "tiger", "Taïgueur" }, { "sweet", "Souite" }, { "smile", "Smaïle" }, { "happy", "Hapi" }, { "dark", "Darke" },
        };

        static readonly StringBuilder nb = new(48);
        static readonly List<string> tokens = new(8), kept = new(8);
        static readonly object gate = new();

        /// <summary>
        /// A viewer's name as the voice should say it, or null when nothing in it can be said. Expects the moderated
        /// name (ChatFilter.Name): masking is the caller's business. At most <paramref name="max"/> characters, cut on
        /// a word.
        /// </summary>
        public static string Name(string name, int max = 16)
        {
            if (string.IsNullOrWhiteSpace(name)) return null;
            try
            {
                lock (gate) return NameUnsafe(name, Math.Max(4, max));
            }
            catch (Exception)
            {
                return null; // a name never breaks the show
            }
        }

        static string NameUnsafe(string name, int max)
        {
            string s = name;
            // Fancy unicode letters (𝓜𝓪𝔁, fullwidth) back to plain ones.
            try { s = s.Normalize(NormalizationForm.FormKC); }
            catch (Exception) { }
            s = StripXx(s);

            Tokenize(s, tokens);
            if (tokens.Count == 0) return null;

            // Digits: one short number is a name's ("zoe92"); several groups or long ones are noise ("2k8", "2008").
            int numbers = 0;
            foreach (var t in tokens) if (char.IsDigit(t[0])) numbers++;
            bool hasWord = false;
            foreach (var t in tokens) if (!char.IsDigit(t[0]) && IsWord(t)) hasWord = true;

            kept.Clear();
            foreach (var t in tokens)
            {
                if (char.IsDigit(t[0]))
                {
                    bool keep = numbers == 1 && t.Length <= 2 && !(t.Length == 2 && t[0] == '0');
                    if (keep || !hasWord) kept.Add(t);
                    continue;
                }
                string low = t.ToLowerInvariant();
                if (hasWord && (Noise.Contains(low) || !IsWord(t))) continue;
                kept.Add(low);
            }
            if (kept.Count == 0)
            {
                // All noise ("ttv", "xx"): say the first token rather than nothing.
                kept.Add(tokens[0].ToLowerInvariant());
            }
            // A name made only of digits keeps at most its first number.
            bool onlyDigits = true;
            foreach (var t in kept) if (!char.IsDigit(t[0])) onlyDigits = false;
            if (onlyDigits && (kept[0].Length > 4)) return null;

            nb.Clear();
            int words = 0;
            foreach (var t in kept)
            {
                string w = char.IsDigit(t[0]) ? t : NameWords.TryGetValue(t, out var said) ? said : Capital(t);
                if (words > 0 && (nb.Length + 1 + w.Length > max || words >= 4)) break;
                if (words > 0) nb.Append(' ');
                nb.Append(w.Length > max ? w.Substring(0, max) : w);
                words++;
            }
            string r = nb.ToString().Trim();
            return r.Length == 0 ? null : r;
        }

        /// <summary>"XxDarkxX", "xx_dark_xx" → "Dark": the x wrapping, on both sides (or one side behind a separator).</summary>
        static string StripXx(string s)
        {
            int a = 0, b = s.Length;
            while (a < b && (s[a] == 'x' || s[a] == 'X')) a++;
            while (b > a && (s[b - 1] == 'x' || s[b - 1] == 'X')) b--;
            bool front = a >= 2, back = s.Length - b >= 2;
            bool frontSep = front && a < s.Length && !char.IsLetterOrDigit(s[a]);
            bool backSep = back && b > 0 && !char.IsLetterOrDigit(s[b - 1]);
            if (b - a < 3) return s;
            if (front && back) return s.Substring(a, b - a);
            if (front && frontSep) return s.Substring(a);
            if (back && backSep) return s.Substring(0, b);
            return s;
        }

        /// <summary>
        /// Splits on anything not a Latin letter or a digit, between letters and digits, on camelCase ("MaxOff"), at
        /// the end of a capital run ("TTVIlyes"), and glued tags ("emmatv"). Undoes leetspeak between letters,
        /// squeezes "maaaax" to "max" (in <see cref="Flush"/>).
        /// </summary>
        static void Tokenize(string s, List<string> into)
        {
            into.Clear();
            var cur = new StringBuilder(16);
            int kind = 0; // 0 none, 1 letters, 2 digits
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                // Leetspeak: a 0 1 3 4 5 7 with a letter on both sides is a letter ("d4rk", "k4rim").
                if (kind == 1 && Leet(c) != '\0' && i + 1 < s.Length && IsLatin(s[i + 1]))
                    c = Leet(c);
                if (IsLatin(c))
                {
                    if (kind == 1 && cur.Length > 0)
                    {
                        char prev = cur[cur.Length - 1];
                        bool camel = char.IsLower(prev) && char.IsUpper(c);
                        bool acronymEnd = char.IsUpper(prev) && char.IsUpper(c) && i + 1 < s.Length && char.IsLower(s[i + 1]) && cur.Length >= 2;
                        if (camel || acronymEnd) Flush(cur, into);
                    }
                    else if (kind == 2) Flush(cur, into);
                    cur.Append(c);
                    kind = 1;
                }
                else if (c >= '0' && c <= '9')
                {
                    if (kind == 1) Flush(cur, into);
                    cur.Append(c);
                    kind = 2;
                }
                else
                {
                    Flush(cur, into);
                    kind = 0;
                }
            }
            Flush(cur, into);

            // Glued tags at the end of a word: "emmatv" → "emma" + "tv" (only when what is left still sounds like a word).
            for (int t = 0; t < into.Count; t++)
            {
                string low = into[t].ToLowerInvariant();
                if (Noise.Contains(low)) continue;
                foreach (var suffix in GluedSuffixes)
                {
                    if (low.Length - suffix.Length < 3 || !low.EndsWith(suffix, StringComparison.Ordinal)) continue;
                    string head = into[t].Substring(0, low.Length - suffix.Length);
                    if (!IsWord(head)) continue;
                    into[t] = head;
                    into.Insert(t + 1, suffix);
                    break;
                }
            }
        }

        static void Flush(StringBuilder cur, List<string> into)
        {
            if (cur.Length == 0) return;
            // "maaaax": a letter three times or more in a row is said once (two stay: "emma", "anna").
            for (int i = cur.Length - 1; i >= 2; i--)
            {
                char c = char.ToLowerInvariant(cur[i]);
                if (char.IsLetter(c) && char.ToLowerInvariant(cur[i - 1]) == c && char.ToLowerInvariant(cur[i - 2]) == c)
                {
                    int j = i - 2;
                    while (j > 0 && char.ToLowerInvariant(cur[j - 1]) == c) j--;
                    cur.Remove(j + 1, i - j);
                    i = j + 1;
                }
            }
            into.Add(cur.ToString());
            cur.Clear();
        }

        static char Leet(char c) => c switch
        {
            '0' => 'o', '1' => 'i', '3' => 'e', '4' => 'a', '5' => 's', '7' => 't', '@' => 'a', '$' => 's',
            _ => '\0',
        };

        /// <summary>Latin letters only: a French voice says nothing useful for 猫 or кот.</summary>
        static bool IsLatin(char c) => (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= 'À' && c <= 'ɏ' && c != '×' && c != '÷');

        /// <summary>Two letters or more with a vowel: the voice can say it as a word (else it spells it: "xd", "jsp").</summary>
        static bool IsWord(string t)
        {
            if (t.Length < 2) return false;
            foreach (char c in t)
                if ("aeiouyAEIOUYàâäéèêëîïôöùûüÿæœÀÂÄÉÈÊËÎÏÔÖÙÛÜŸÆŒ".IndexOf(c) >= 0) return true;
            return false;
        }

        static string Capital(string t) => t.Length == 0 ? t : char.ToUpperInvariant(t[0]) + t.Substring(1).ToLowerInvariant();

        // ---------- Phrases ----------

        /// <summary>Words of the show and English words the French voice says badly, respelled the French way.</summary>
        static readonly Dictionary<string, string> PhraseWords = new()
        {
            { "chat", "tchate" }, { "tchat", "tchate" }, // the live's chat, not the cat
            { "show", "chô" }, { "shows", "chôs" },
            { "fan", "fane" }, { "fans", "fanes" }, { "club", "cleub" }, { "clubs", "cleubs" },
            { "follow", "folo" }, { "follows", "folos" }, { "follower", "folowère" }, { "followers", "folowères" },
            { "live", "laïve" }, { "lives", "laïves" },
            { "like", "laïke" }, { "likes", "laïkes" }, { "likez", "laïkez" }, { "liker", "laïker" }, { "liké", "laïké" },
            { "tesla", "tèssla" },
            { "ko", "kao" }, { "ok", "oké" }, { "okay", "oké" },
            { "stream", "strime" }, { "streamer", "strimeur" }, { "tiktok", "tik tok" }, { "twitch", "touitche" },
            { "gift", "guift" }, { "gifts", "guifts" }, { "kill", "kil" }, { "kills", "kils" }, { "spawn", "spône" },
            { "replay", "riplé" }, { "cool", "coule" }, { "wow", "waou" }, { "vs", "contre" }, { "gg", "gé gé" },
            { "xp", "expé" }, { "regen", "régène" }, { "fun", "feune" }, { "team", "tim" },
        };

        static readonly Regex KnockOut = new(@"\b[Kk]\.\s?[Oo]\b\.?", RegexOptions.CultureInvariant);
        static readonly Regex OneFeminine = new(@"\b1 (élimination|manche|victoire|seconde|minute|fois|pièce|série|étoile|couronne|vie|bombe)(s?)\b", RegexOptions.CultureInvariant);
        static readonly Regex Bangs = new(@"([!?])[!?]+", RegexOptions.CultureInvariant);
        static readonly Regex Dots = new(@"\.{4,}|…", RegexOptions.CultureInvariant);
        static readonly Regex Spaces = new(@"\s{2,}", RegexOptions.CultureInvariant);
        static readonly StringBuilder pb = new(160);

        /// <summary>A whole line as the voice should read it (see the class). Never null, never throws.</summary>
        public static string Phrase(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return "";
            try
            {
                lock (gate) return PhraseUnsafe(text);
            }
            catch (Exception)
            {
                return text;
            }
        }

        static string PhraseUnsafe(string text)
        {
            string s = text.Trim();
            // A line in capitals (a HUD banner said aloud): to sentence case, or every short word would be spelled.
            int letters = 0, upper = 0;
            foreach (char c in s)
                if (char.IsLetter(c))
                {
                    letters++;
                    if (char.IsUpper(c)) upper++;
                }
            if (letters >= 6 && upper * 10 >= letters * 7) s = char.ToUpperInvariant(s[0]) + s.Substring(1).ToLowerInvariant();
            s = KnockOut.Replace(s, "kao");
            s = OneFeminine.Replace(s, m => "une " + m.Groups[1].Value + m.Groups[2].Value);
            s = Bangs.Replace(s, "$1");
            s = Dots.Replace(s, "..."); // the voice pauses on "...": kept, just tidied

            pb.Clear();
            int i = 0;
            while (i < s.Length)
            {
                if (!IsLatin(s[i]))
                {
                    pb.Append(s[i++]);
                    continue;
                }
                int start = i;
                while (i < s.Length && IsLatin(s[i])) i++;
                string word = s.Substring(start, i - start);
                pb.Append(SayWord(word));
            }
            s = Spaces.Replace(pb.ToString(), " ").Trim();
            // A final full stop gives the voice its falling end; without it the line sounds cut.
            if (s.Length > 0 && ".!?".IndexOf(s[s.Length - 1]) < 0) s += ".";
            return s;
        }

        static string SayWord(string word)
        {
            string low = word.ToLowerInvariant();
            if (PhraseWords.TryGetValue(low, out var said))
                return char.IsUpper(word[0]) ? char.ToUpperInvariant(said[0]) + said.Substring(1) : said;
            // ALL CAPS (from the HUD's texts: "SURVIS", "SOUTIEN DU LIVE") is spelled letter by letter by the voice.
            if (word.Length >= 4 && IsAllCaps(word)) return Capital(word);
            return word;
        }

        static bool IsAllCaps(string w)
        {
            foreach (char c in w)
                if (char.IsLetter(c) && !char.IsUpper(c)) return false;
            return true;
        }

        // ---------- Self-check ----------

        /// <summary>The cases the voice got wrong in tests, and a few more. Returns the failures ("" when all pass).</summary>
        public static string Check()
        {
            var fails = new StringBuilder();
            void Is(string got, string want, string input)
            {
                if (got != want) fails.Append($"« {input} » → « {got} » (attendu « {want} »)\n");
            }
            Is(Name("yanis2k8"), "Yaniss", "yanis2k8");
            Is(Name("ilyes_ttv"), "Iliesse", "ilyes_ttv");
            Is(Name("max_off"), "Max", "max_off");
            Is(Name("emma.tv"), "Emma", "emma.tv");
            Is(Name("emmatv"), "Emma", "emmatv");
            Is(Name("manon_fr"), "Manon", "manon_fr");
            Is(Name("zoe92"), "Zoé 92", "zoe92");
            Is(Name("zoe 92"), "Zoé 92", "zoe 92");
            Is(Name("maaaax"), "Max", "maaaax");
            Is(Name("XxDARKxX"), "Darke", "XxDARKxX");
            Is(Name("xx_lea_xx"), "Léa", "xx_lea_xx");
            Is(Name("user8273645"), "Youzeur", "user8273645");
            Is(Name("LEA_92"), "Léa 92", "LEA_92");
            Is(Name("d4rk_k1ng"), "Darke Kinngue", "d4rk_k1ng");
            Is(Name("TTVIlyes"), "Iliesse", "TTVIlyes");
            Is(Name("MaxOff"), "Max", "MaxOff");
            Is(Name("lea2008"), "Léa", "lea2008");
            Is(Name("kevin_007"), "Kévin", "kevin_007");
            Is(Name("jean-pierre"), "Jean Pierre", "jean-pierre");
            Is(Name("🔥sarah🔥"), "Sarah", "🔥sarah🔥");
            Is(Name("ttv"), "Ttv", "ttv");
            Is(Name("xd"), "Xd", "xd");
            Is(Name("Alexx"), "Alexx", "Alexx");
            Is(Name("Max"), "Max", "Max");
            Is(Name("12345678"), null, "12345678");
            Is(Name("猫"), null, "猫");
            Is(Phrase("Tout le chat est K.O. !"), "Tout le tchate est kao !", "K.O.");
            Is(Phrase("Le chat mène 1 à 0."), "Le tchate mène 1 à 0.", "score");
            Is(Phrase("Likez, likez !"), "Laïkez, laïkez !", "likez");
            Is(Phrase("Merci lea pour le follow"), "Merci lea pour le folo.", "follow");
            Is(Phrase("Léa rejoint le fan club !"), "Léa rejoint le fane cleub !", "fan club");
            Is(Phrase("Bienvenue sur SURVIS !!"), "Bienvenue sur Survis !", "SURVIS");
            Is(Phrase("pompe, revolver, machette ou tesla."), "pompe, revolver, machette ou tèssla.", "tesla");
            Is(Phrase("La couronne pour Max, avec 1 éliminations !"), "La couronne pour Max, avec une éliminations !", "1 f.");
            Is(Phrase("Max, soutien du live, est dans la salle"), "Max, soutien du laïve, est dans la salle.", "live");
            Is(Phrase("Que le show commence !"), "Que le chô commence !", "show");
            Is(Phrase("TUÉS DU LIVE · 1 MANCHE"), "Tués du laïve · une manche.", "capitales");
            Is(Phrase("J'entends des pas... Le Patron approche !"), "J'entends des pas... Le Patron approche !", "...");
            // Whole words only: no respelling inside a French word, accents and apostrophes kept.
            Is(Phrase("Un achat d'olive au showroom, c'est livré"), "Un achat d'olive au showroom, c'est livré.", "mots entiers");
            Is(Phrase("Le Chat gagne, l'équipe tesla aussi"), "Le Tchate gagne, l'équipe tèssla aussi.", "majuscule");
            Is(Name("Olive"), "Olive", "Olive");
            Is(Name("user8273645123"), "Youzeur", "user8273645123");
            return fails.ToString();
        }

#if UNITY_EDITOR
        /// <summary>Editor only: the self-check runs at each Play and complains in the Console if a rule broke.</summary>
        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.AfterSceneLoad)]
        static void CheckInEditor()
        {
            string fails = Check();
            if (fails.Length > 0) UnityEngine.Debug.LogWarning("[SURVIS] LiveSpeech : prononciation, règles cassées :\n" + fails);
        }
#endif
    }
}
