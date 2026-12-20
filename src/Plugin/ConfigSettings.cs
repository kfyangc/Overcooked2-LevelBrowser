using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx;
using BepInEx.Bootstrap;
using BepInEx.Configuration;

namespace LevelBrowser
{
    // Standard duck-typed attributes recognized by BepInEx ConfigurationManager and OC2ModSettings.
    internal sealed class ConfigurationManagerAttributes
    {
        public string DispName;
        public string Category;
        public string Description;
        public int? Order;
        public bool? Browsable;
        public Func<object, string> ObjToStr;
        public Func<string, object> StrToObj;
    }

    internal sealed class ConfigSettings : IDisposable
    {
        internal const string PluginGuid = "oc2.levelbrowser";
        internal const string ModSettingsGuid = "com.ch3ngyz.plugin.overcooked2.modsettings";
        internal const string BrowserSection = "Browser";

        internal static readonly string[] Locales = {
            "en", "fr", "it", "de", "es", "ru", "pt-BR", "pl", "zh-CN", "ja", "ko", "zh-TW"
        };

        internal static readonly ConfigurationManagerAttributes HiddenTag = new ConfigurationManagerAttributes
        {
            Browsable = false
        };

        internal enum EntryText
        {
            ModName,
            GroupBrowser,
            InitialFocusName,
            InitialFocusDesc,
            StoryEntryAtTopName,
            StoryEntryAtTopDesc,
            SkipExitConfirmationName,
            SkipExitConfirmationDesc,
            RandomAutoStartName,
            RandomAutoStartDesc,
            EarlyFourStarsName,
            EarlyFourStarsDesc,
            FocusOfficial,
            FocusFavorites,
            FocusDiy,
            FocusFirstCard,
            Count
        }

        // Column order follows SupportedLanguages and Words:
        // 0:en, 1:fr, 2:it, 3:de, 4:es, 5:ru, 6:pt-BR, 7:pl, 8:zh-CN, 9:ja, 10:ko, 11:zh-TW
        static readonly string[][] Rows = {
            // ModName
            new[] {
                "Level Browser", "Sélecteur de niveaux", "Selettore livelli", "Level-Auswahl",
                "Selector de niveles", "Выбор уровней", "Seletor de fases", "Wybór poziomów",
                "厨房速选", "キッチン一覧", "주방 선택", "廚房速選"
            },
            // GroupBrowser
            new[] {
                "Browser", "Sélecteur", "Selettore", "Auswahl",
                "Selector", "Выбор", "Seletor", "Przeglądarka",
                "选关器", "ステージ選択", "스테이지 선택", "選關器"
            },
            // InitialFocusName
            new[] {
                "Initial focus", "Focus initial", "Focus iniziale", "Startfokus",
                "Enfoque inicial", "Начальный фокус", "Foco inicial", "Domyślny fokus",
                "打开时默认焦点", "開いた時の初期フォーカス", "열 때 기본 포커스", "開啟時預設焦點"
            },
            // InitialFocusDesc
            new[] {
                "Initial focus when opening from the main menu. DIY falls back to Official without DIYLevel. FirstCard focuses the first story card.",
                "Focus initial à l'ouverture depuis le menu principal. DIY revient sur Officiel sans DIYLevel. Première carte cible la première carte de l'histoire.",
                "Focus iniziale all'apertura dal menu principale. DIY torna a Ufficiali senza DIYLevel. Prima scheda seleziona la prima scheda della storia.",
                "Anfangsfokus beim Öffnen aus dem Hauptmenü. DIY fällt ohne DIYLevel auf Offiziell zurück. Erste Karte fokussiert die erste Story-Karte.",
                "Enfoque inicial al abrir desde el menú principal. DIY vuelve a Oficiales sin DIYLevel. Primera tarjeta enfoca la primera tarjeta de historia.",
                "Начальный фокус при открытии из главного меню. DIY переходит к Официальным без DIYLevel. Первая карточка выбирает первую карточку истории.",
                "Foco inicial ao abrir pelo menu principal. DIY volta para Oficiais sem DIYLevel. Primeiro cartão foca o primeiro cartão da história.",
                "Początkowy fokus po otwarciu z menu głównego. DIY wraca do Oficjalnych bez DIYLevel. Pierwsza karta ustawia fokus na pierwszej karcie fabuły.",
                "从主菜单打开选关界面时的初始焦点。未安装 DIYLevel 时，DIY 会回退到官方关卡；首张关卡卡片会直接聚焦故事模式第一张卡片。",
                "メインメニューから開いた時の初期フォーカス。DIYLevel 未導入時は DIY が公式ステージに戻ります。先頭カードはストーリー最初のカードに合わせます。",
                "메인 메뉴에서 열 때의 초기 포커스입니다. DIYLevel이 없으면 DIY는 공식 스테이지로 돌아갑니다. 첫 번째 카드는 스토리의 첫 카드에 포커스를 맞춥니다.",
                "從主選單開啟選關介面時的初始焦點。未安裝 DIYLevel 時，DIY 會退回官方關卡；首張關卡卡片會直接聚焦故事模式第一張卡片。"
            },
            // StoryEntryAtTopName
            new[] {
                "Place entry at top", "Placer l'entrée en haut", "Posiziona voce in alto", "Eintrag oben platzieren",
                "Colocar entrada arriba", "Поместить пункт сверху", "Colocar entrada no topo", "Umieść wpis na górze",
                "故事模式入口置顶", "ストーリー入口を先頭に配置", "스토리 메뉴 맨 위에 배치", "故事模式入口置頂"
            },
            // StoryEntryAtTopDesc
            new[] {
                "Place the LevelBrowser entry first in the Story Mode menu, above Continue. When disabled, place it at the bottom.",
                "Place l'entrée du sélecteur en haut du menu Histoire, au-dessus de Continuer. Désactivé : la place tout en bas.",
                "Posiziona la voce del selettore in cima al menu Storia, sopra Continua. Se disattivata, la posiziona in fondo.",
                "Platziert den Eintrag im Story-Menü ganz oben über Fortsetzen. Deaktiviert wird er ganz unten angezeigt.",
                "Coloca la entrada del selector al principio del menú Historia, sobre Continuar. Si está desactivado, se coloca abajo.",
                "Размещает пункт выбора уровней вверху меню истории, над «Продолжить». Если отключено — в самом низу.",
                "Coloca a entrada do seletor no topo do menu História, acima de Continuar. Quando desativado, fica na parte inferior.",
                "Umieszcza wpis wyboru poziomów na górze menu Fabuły, nad Kontynuuj. Po wyłączeniu trafia na sam dół.",
                "将选关入口放在故事模式菜单首位（「继续」上方）。关闭时放在菜单底部。",
                "ストーリーメニューの先頭（「つづきから」の上）に入口を配置します。オフにすると最下部に配置します。",
                "스토리 모드 메뉴의 맨 위(계속하기 위)에 항목을 배치합니다. 끄면 맨 아래에 배치합니다.",
                "將選關入口放在故事模式選單首位（「繼續」上方）。關閉時放在選單底部。"
            },
            // SkipExitConfirmationName
            new[] {
                "Skip exit confirmation", "Ignorer la confirmation de sortie", "Salta conferma di uscita", "Beenden-Bestätigung überspringen",
                "Omitir confirmación al salir", "Пропускать подтверждение выхода", "Pular confirmação ao sair", "Pomiń potwierdzenie wyjścia",
                "跳过退出确认", "終了確認をスキップ", "나가기 확인 건너뛰기", "略過退出確認"
            },
            // SkipExitConfirmationDesc
            new[] {
                "Exit the level browser immediately when pressing Back at the top level instead of showing the exit confirmation prompt.",
                "Quitte immédiatement le sélecteur en appuyant sur Retour au niveau principal au lieu d'afficher la confirmation de sortie.",
                "Esce subito dal selettore premendo Indietro al livello principale invece di mostrare la richiesta di conferma.",
                "Verlässt die Level-Auswahl beim Drücken von Zurück auf oberster Ebene sofort, ohne den Bestätigungsdialog anzuzeigen.",
                "Sale del selector de niveles de inmediato al pulsar Volver en el nivel principal en lugar de mostrar la confirmación.",
                "Сразу закрывает выбор уровней при нажатии «Назад» на верхнем уровне вместо показа окна подтверждения.",
                "Sai do seletor imediatamente ao pressionar Voltar no nível principal em vez de exibir o aviso de confirmação.",
                "Natychmiast zamyka wybór poziomów po naciśnięciu Wróć na głównym ekranie zamiast pokazywać okno potwierdzenia.",
                "在选关顶层按返回键时直接退出选关界面，不再弹出退出确认提示。",
                "トップ画面で戻るを押した時、終了確認ダイアログを出さずにすぐステージ選択を終了します。",
                "최상위 화면에서 뒤로 가기를 누를 때 나가기 확인 창을 띄우지 않고 바로 스테이지 선택을 종료합니다.",
                "在選關頂層按返回鍵時直接退出選關介面，不再彈出退出確認提示。"
            },
            // RandomAutoStartName
            new[] {
                "Start after random pick", "Lancer après le tirage", "Avvia dopo il sorteggio", "Nach Zufallsauswahl starten",
                "Iniciar tras el sorteo", "Запускать после жеребьёвки", "Iniciar após o sorteio", "Uruchom po losowaniu",
                "抽中后直接开局", "抽選後すぐに開始", "추첨 후 바로 시작", "抽中後直接開局"
            },
            // RandomAutoStartDesc
            new[] {
                "Start the selected DIY level after drawing. Turn off to review the pick or draw again.",
                "Lance le niveau DIY tiré au sort. Désactivez pour vérifier le choix ou relancer le tirage.",
                "Avvia il livello DIY estratto. Disattiva per controllare il risultato o ripetere il sorteggio.",
                "Startet das ausgeloste DIY-Level. Deaktivieren, um die Auswahl zu prüfen oder erneut zu würfeln.",
                "Inicia el nivel DIY sorteado. Desactiva para revisar la selección o volver a sortear.",
                "Запускать выбранный случайно уровень DIY. Отключите для просмотра или повторного выбора.",
                "Inicia a fase DIY sorteada. Desative para conferir a escolha ou sortear novamente.",
                "Uruchamia wylosowany poziom DIY. Wyłącz, aby sprawdzić wybór lub losować ponownie.",
                "抽中 DIY 关卡后进入正常开局流程。关闭后只选中关卡，可重抽或手动确认。",
                "抽選したDIYステージを開始します。オフにすると、結果を確認してから再抽選や開始ができます。",
                "추첨한 DIY 레벨을 시작합니다. 끄면 결과를 확인하고 다시 뽑거나 직접 시작할 수 있습니다.",
                "抽中 DIY 關卡後進入正常開局流程。關閉後只選取關卡，可重抽或手動確認。"
            },
            // EarlyFourStarsName
            new[] {
                "Early four stars", "Quatre étoiles anticipées", "Quattro stelle anticipate", "Vier Sterne vorab",
                "Cuatro estrellas anticipadas", "Ранние четыре звезды", "Quatro estrelas antecipadas", "Wczesne cztery gwiazdki",
                "提前解锁四星", "4つ星を早期解放", "4성 조기 해금", "提前解鎖四星"
            },
            // EarlyFourStarsDesc
            new[] {
                "Permanently enable four stars on the selected official campaign save in normal mode. Fourth stars count towards unlocks. Disabling this option does not revert saved progress.",
                "Active définitivement les 4 étoiles sur la sauvegarde officielle choisie en mode normal. Les quatrièmes étoiles comptent pour les déblocages. Désactiver cette option n'annule pas la progression enregistrée.",
                "Attiva permanentemente le 4 stelle sul salvataggio ufficiale selezionato in modalità normale. Le quarte stelle valgono per gli sblocchi. Disattivare l'opzione non annulla i progressi salvati.",
                "Aktiviert dauerhaft 4 Sterne im gewählten offiziellen Kampagnen-Spielstand im normalen Modus. Vierte Sterne zählen für Freischaltungen. Das Deaktivieren macht gespeicherten Fortschritt nicht rückgängig.",
                "Activa permanentemente las 4 estrellas en la partida oficial elegida en modo normal. Las cuartas estrellas cuentan para desbloqueos. Desactivar esta opción no revierte el progreso guardado.",
                "Навсегда включает 4 звезды в выбранном официальном сохранении в обычном режиме. Четвёртые звёзды учитываются для открытий. Отключение не откатывает сохранённый прогресс.",
                "Ativa permanentemente 4 estrelas no save oficial selecionado no modo normal. As quartas estrelas contam para desbloqueios. Desativar esta opção não reverte o progresso salvo.",
                "Na stałe włącza 4 gwiazdki na wybranym oficjalnym zapisie w trybie normalnym. Czwarte gwiazdki liczą się do odblokowań. Wyłączenie opcji nie cofa zapisanego postępu.",
                "在正常模式下为所选官方战役存档永久开启四星评价，第四颗星计入关卡解锁进度。关闭此选项不会回退已保存的四星进度。",
                "通常モードで選択した公式セーブの4つ星を恒久的に有効化します。4つ目の星も解放条件に算入されます。オフにしても保存済み進行は元に戻りません。",
                "일반 모드에서 선택한 공식 캠페인 저장 파일에 4성을 영구 활성화합니다. 네 번째 별도 해금 조건에 포함되며, 꺼도 저장된 진행도는 되돌아가지 않습니다.",
                "在正常模式下為所選官方戰役存檔永久開啟四星評價，第四顆星計入關卡解鎖進度。關閉此選項不會回退已儲存的四星進度。"
            },
            // FocusOfficial
            new[] {
                "Official levels", "Niveaux officiels", "Livelli ufficiali", "Offizielle Level",
                "Niveles oficiales", "Официальные уровни", "Fases oficiais", "Oficjalne poziomy",
                "官方关卡", "公式ステージ", "공식 스테이지", "官方關卡"
            },
            // FocusFavorites
            new[] {
                "Favorites", "Favoris", "Preferiti", "Favoriten",
                "Favoritos", "Избранное", "Favoritos", "Ulubione",
                "我的收藏", "お気に入り", "즐겨찾기", "我的收藏"
            },
            // FocusDiy
            new[] {
                "DIY", "DIY", "DIY", "DIY",
                "DIY", "DIY", "DIY", "DIY",
                "DIY 关卡", "DIY", "DIY", "DIY 關卡"
            },
            // FocusFirstCard
            new[] {
                "First card", "Première carte", "Prima scheda", "Erste Karte",
                "Primera tarjeta", "Первая карточка", "Primeiro cartão", "Pierwsza karta",
                "首张关卡卡片", "先頭カード", "첫 번째 카드", "首張關卡卡片"
            }
        };

        sealed class BoundEntry
        {
            internal string Section;
            internal string Key;
            internal EntryText GroupText;
            internal EntryText NameText;
            internal EntryText DescText;
            internal ConfigurationManagerAttributes Attributes;
        }

        readonly List<BoundEntry> entries = new List<BoundEntry>();
        readonly Action<string> warn;
        object modSettingsProvider;
        IDisposable modSettingsLease;

        internal ConfigSettings(Action<string> warn = null)
        {
            this.warn = warn;
        }

        internal static int NormalizeLanguage(int lang) => lang >= 0 && lang < Words.LanguageCount ? lang : 0;

        internal static int LiveLanguage()
        {
            try { return NormalizeLanguage((int)Localization.GetLanguage()); }
            catch (Exception) { return NormalizeLanguage(Words.Language); }
        }

        internal static string GetText(int lang, EntryText key)
        {
            int index = (int)key;
            if (index < 0 || index >= Rows.Length) return "";
            return Rows[index][NormalizeLanguage(lang)];
        }

        static string EscapeSegment(string value) => value.Replace("~", "~0").Replace("/", "~1");

        internal static string GroupKey(string category) => "group/" + EscapeSegment(category);

        internal static string ConfigNameKey(string section, string key) =>
            "config/" + EscapeSegment(section) + "/" + EscapeSegment(key);

        internal static string ConfigDescKey(string section, string key) =>
            ConfigNameKey(section, key) + "/description";

        internal static string FormatEntryFocus(object value) => FormatEntryFocus(LiveLanguage(), value);

        internal static string FormatEntryFocus(int lang, object value)
        {
            if (!(value is Browser.EntryFocus focus))
            {
                return value == null ? "" : value.ToString();
            }
            switch (focus)
            {
                case Browser.EntryFocus.Favorites: return GetText(lang, EntryText.FocusFavorites);
                case Browser.EntryFocus.DIY: return GetText(lang, EntryText.FocusDiy);
                case Browser.EntryFocus.FirstCard: return GetText(lang, EntryText.FocusFirstCard);
                default: return GetText(lang, EntryText.FocusOfficial);
            }
        }

        internal static object ParseEntryFocus(string text)
        {
            string trimmed = text == null ? "" : text.Trim();
            if (trimmed.Length == 0)
            {
                throw new FormatException("EntryFocus value is empty.");
            }
            if (TryParseEnum(trimmed, out Browser.EntryFocus parsed))
            {
                return parsed;
            }
            var values = new[]
            {
                Browser.EntryFocus.Official,
                Browser.EntryFocus.Favorites,
                Browser.EntryFocus.DIY,
                Browser.EntryFocus.FirstCard
            };
            for (int lang = 0; lang < Words.LanguageCount; lang++)
            {
                foreach (var candidate in values)
                {
                    if (string.Equals(FormatEntryFocus(lang, candidate), trimmed, StringComparison.OrdinalIgnoreCase))
                    {
                        return candidate;
                    }
                }
            }
            throw new FormatException("Unknown EntryFocus value: " + trimmed);
        }

        static bool TryParseEnum(string text, out Browser.EntryFocus value)
        {
            try
            {
                value = (Browser.EntryFocus)Enum.Parse(typeof(Browser.EntryFocus), text, true);
                return Enum.IsDefined(typeof(Browser.EntryFocus), value);
            }
            catch (Exception)
            {
                value = Browser.EntryFocus.Official;
                return false;
            }
        }

        internal ConfigEntry<T> Bind<T>(
            ConfigFile config,
            string section,
            string key,
            T defaultValue,
            EntryText groupText,
            EntryText nameText,
            EntryText descText,
            int order,
            Func<object, string> formatter = null,
            Func<string, object> parser = null)
        {
            var attrs = new ConfigurationManagerAttributes
            {
                DispName = GetText(0, nameText),
                Category = section,
                Description = GetText(0, descText),
                Order = order,
                ObjToStr = formatter,
                StrToObj = parser
            };
            var bound = new BoundEntry
            {
                Section = section,
                Key = key,
                GroupText = groupText,
                NameText = nameText,
                DescText = descText,
                Attributes = attrs
            };
            entries.Add(bound);
            return config.Bind(section, key, defaultValue, new ConfigDescription(GetText(0, descText), null, attrs));
        }

        internal IDictionary<string, IDictionary<string, string>> BuildModSettingsTranslations()
        {
            var result = new Dictionary<string, IDictionary<string, string>>(StringComparer.Ordinal);
            for (int lang = 0; lang < Locales.Length; lang++)
            {
                var table = new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    { "mod", GetText(lang, EntryText.ModName) }
                };
                foreach (var entry in entries)
                {
                    string groupKey = GroupKey(entry.Section);
                    if (!table.ContainsKey(groupKey))
                    {
                        table.Add(groupKey, GetText(lang, entry.GroupText));
                    }
                    table[ConfigNameKey(entry.Section, entry.Key)] = GetText(lang, entry.NameText);
                    table[ConfigDescKey(entry.Section, entry.Key)] = GetText(lang, entry.DescText);
                }
                result.Add(Locales[lang], table);
            }
            return result;
        }

        internal void SyncLanguage() => SyncLanguage(Words.Language);

        internal void SyncLanguage(int lang)
        {
            int normalized = NormalizeLanguage(lang);
            bool modSettingsActive = modSettingsLease != null;
            foreach (var entry in entries)
            {
                entry.Attributes.DispName = GetText(normalized, entry.NameText);
                entry.Attributes.Description = GetText(normalized, entry.DescText);
                // OC2ModSettings resolves group translations from Metadata.Category. Keep the raw section key
                // stable while OC2ModSettings owns live translations; localize Category directly for other UIs.
                entry.Attributes.Category = modSettingsActive ? entry.Section : GetText(normalized, entry.GroupText);
            }
        }

        internal bool TryConnectModSettings()
        {
            if (!Chainloader.PluginInfos.TryGetValue(ModSettingsGuid, out PluginInfo info) ||
                info == null || info.Instance == null)
            {
                ReleaseModSettings();
                SyncLanguage();
                return false;
            }
            object provider = info.Instance;
            if (ReferenceEquals(provider, modSettingsProvider) && modSettingsLease != null)
            {
                return true;
            }
            ReleaseModSettings();
            try
            {
                Type type = provider.GetType();
                MethodInfo apiVersion = type.GetMethod("GetApiVersionV1", BindingFlags.Instance | BindingFlags.Public, null, Type.EmptyTypes, null);
                MethodInfo status = type.GetMethod("GetStatusV1", BindingFlags.Instance | BindingFlags.Public, null, Type.EmptyTypes, null);
                MethodInfo register = type.GetMethod(
                    "RegisterTranslationsV1",
                    BindingFlags.Instance | BindingFlags.Public,
                    null,
                    new[] { typeof(string), typeof(IDictionary<string, IDictionary<string, string>>) },
                    null);
                if (apiVersion == null || status == null || register == null)
                {
                    return false;
                }
                if (!(apiVersion.Invoke(provider, null) is int version) || version != 1)
                {
                    return false;
                }
                if (!string.Equals(status.Invoke(provider, null) as string, "ready", StringComparison.Ordinal))
                {
                    return false;
                }
                modSettingsLease = register.Invoke(provider, new object[] { PluginGuid, BuildModSettingsTranslations() }) as IDisposable;
                modSettingsProvider = modSettingsLease != null ? provider : null;
                SyncLanguage();
                return modSettingsLease != null;
            }
            catch (Exception error)
            {
                ReleaseModSettings();
                warn?.Invoke("[ConfigSettings] OC2ModSettings registration failed: " + error.Message);
                return false;
            }
        }

        void ReleaseModSettings()
        {
            var lease = modSettingsLease;
            modSettingsLease = null;
            modSettingsProvider = null;
            if (lease == null) return;
            try { lease.Dispose(); }
            catch (Exception error) { warn?.Invoke("[ConfigSettings] OC2ModSettings lease dispose failed: " + error.Message); }
        }

        public void Dispose()
        {
            ReleaseModSettings();
        }
    }
}
