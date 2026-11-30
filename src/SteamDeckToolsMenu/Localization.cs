using System.Globalization;

namespace SteamDeckToolsMenu
{
    public enum UILanguage
    {
        English,
        Russian
    }

    /// <summary>
    /// Translation of the menu. All code uses English strings; they are
    /// translated when shown. Missing entries are shown in English.
    /// Values stored in settings are never translated.
    /// </summary>
    internal static class Loc
    {
        public static UILanguage Language { get; set; } = UILanguage.English;

        public static event Action? LanguageChanged;

        public static UILanguage SystemDefault
        {
            get
            {
                return CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "ru"
                    ? UILanguage.Russian
                    : UILanguage.English;
            }
        }

        /// <summary>Names shown in the language selector (always in their own language).</summary>
        public static string DisplayName(UILanguage language)
        {
            return language == UILanguage.Russian ? "Русский" : "English";
        }

        public static void Set(UILanguage language)
        {
            if (Language == language)
                return;
            Language = language;
            LanguageChanged?.Invoke();
        }

        public static string T(string text)
        {
            if (Language == UILanguage.English || string.IsNullOrEmpty(text))
                return text;

            if (Russian.TryGetValue(text, out var translated))
                return translated;

            // Partially dynamic texts, e.g. "1500 RPM (target 1600)"
            foreach (var (from, to) in RussianFragments)
            {
                if (text.Contains(from, StringComparison.Ordinal))
                    text = text.Replace(from, to, StringComparison.Ordinal);
            }
            return text;
        }

        public static string? TOrNull(string? text)
        {
            return text is null ? null : T(text);
        }

        private static readonly (string, string)[] RussianFragments =
        {
            ("Running, v", "Работает, v"),
            ("profile: ", "профиль: "),
            (" RPM", " об/мин"),
            ("(target ", "(цель "),
            (" updates/s", " обн./с"),
            ("could not be started and was disabled.", "не удалось запустить, модуль отключён."),
        };

        private static readonly Dictionary<string, string> Russian = new Dictionary<string, string>()
        {
            // Application, pages and footer
            ["Steam Deck Tools Menu"] = "Steam Deck Tools Menu",
            ["Settings"] = "Настройки",
            ["Power Control"] = "Питание и экран",
            ["Performance Overlay"] = "Оверлей",
            ["Fan Control"] = "Вентилятор",
            ["Steam Controller"] = "Контроллер",
            ["PAGE"] = "РАЗДЕЛ",
            ["SELECT"] = "ВЫБРАТЬ",
            ["BACK"] = "НАЗАД",
            ["Open Menu"] = "Открыть меню",
            ["Exit"] = "Выход",

            // Module switches and descriptions
            ["Enable Power Control"] = "Включить «Питание и экран»",
            ["Enable Performance Overlay"] = "Включить оверлей",
            ["Enable Fan Control"] = "Включить управление вентилятором",
            ["Enable Steam Controller"] = "Включить эмуляцию контроллера",
            ["TDP, GPU/CPU clocks, display, FPS limit and per-game profiles."] = "TDP, частоты GPU/CPU, экран, лимит FPS и профили игр.",
            ["FPS, frame time, CPU/GPU/RAM/battery overlay via RivaTuner."] = "FPS, время кадра, CPU/GPU/RAM/батарея поверх игры через RivaTuner.",
            ["Fan curves: Default, Silent, SteamOS and Max."] = "Кривые вентилятора: стандартная, тихая, SteamOS и максимум.",
            ["Desktop, X360 and DS4 controller emulation with shortcuts."] = "Режим рабочего стола, эмуляция X360 и DS4, сочетания кнопок.",
            ["Error"] = "Ошибка",

            // Power Control
            ["Game Profile"] = "Профиль игры",
            ["Profiles"] = "Профиль",
            ["Per-game profile of the foreground game"] = "Отдельные настройки для текущей игры",
            ["Screen & Sound"] = "Экран и звук",
            ["Brightness"] = "Яркость",
            ["Volume"] = "Громкость",
            ["Display"] = "Дисплей",
            ["Resolution"] = "Разрешение",
            ["Refresh Rate"] = "Частота обновления",
            ["FPS Limit"] = "Лимит FPS",
            ["Uses RivaTuner Statistics Server"] = "Использует RivaTuner Statistics Server",
            ["GPU Scaling"] = "Масштабирование GPU",
            ["Sharpening"] = "Резкость",
            ["Colors"] = "Цвета",
            ["Performance"] = "Производительность",
            ["TDP"] = "TDP",
            ["Thermal Power (TDP) Limit"] = "Ограничение мощности (TDP)",
            ["GPU"] = "Частота GPU",
            ["Fixed GPU clock"] = "Фиксированная частота GPU",
            ["CPU"] = "Частота CPU",
            ["Maximum CPU clock"] = "Максимальная частота CPU",
            ["SMT"] = "SMT",
            ["Simultaneous multithreading for the foreground game"] = "Многопоточность (SMT) для текущей игры",
            ["Battery"] = "Батарея",
            ["Charge Limit"] = "Предел заряда",
            ["Maintenance"] = "Обслуживание",
            ["Reset settings to defaults"] = "Сбросить настройки по умолчанию",
            ["Reset display resolution"] = "Сбросить разрешение экрана",
            ["Open game profiles folder"] = "Открыть папку профилей игр",
            ["applying…"] = "применяется…",
            ["profile"] = "профиль",

            // Performance Overlay
            ["Overlay"] = "Оверлей",
            ["Show Overlay"] = "Показывать оверлей",
            ["Shift+F11 toggles, Alt+Shift+F11 cycles the layout"] = "Shift+F11 — вкл/выкл, Alt+Shift+F11 — смена вида",
            ["Overlay Level"] = "Уровень оверлея",
            ["Full Overlay While Menu Is Open"] = "Полный оверлей при открытом меню",
            ["Temporarily shows all sensors while this side bar is visible"] = "Показывает все датчики, пока открыта эта панель",
            ["Sensors"] = "Датчики",
            ["Use Kernel Drivers"] = "Драйверы ядра",
            ["Shows CPU power and fan data. Disable for games with anti-cheat"] = "Мощность CPU и вентилятор. Отключайте для игр с античитом",
            ["RivaTuner Statistics Server"] = "RivaTuner Statistics Server",
            ["Status"] = "Состояние",
            ["Start RivaTuner now"] = "Запустить RivaTuner сейчас",
            ["RivaTuner is not installed"] = "RivaTuner не установлен",
            ["Not installed"] = "Не установлен",
            ["Not running"] = "Не запущен",
            ["Running"] = "Работает",
            ["Starting…"] = "Запускается…",

            // Fan Control
            ["Fan"] = "Вентилятор",
            ["Fan Mode"] = "Режим вентилятора",
            ["Default uses the firmware curve, other modes are software controlled"] = "Default — заводская кривая, остальные режимы управляются программой",
            ["Silent: 4000 RPM at"] = "Тихий: 4000 об/мин при",
            ["Temperature at which the Silent curve reaches 4000 RPM"] = "Температура, при которой тихий режим выходит на 4000 об/мин",
            ["Fan Speed"] = "Обороты",
            ["Firmware controlled"] = "Управляет прошивка",
            ["APU Power"] = "Мощность APU",
            ["CPU Temperature"] = "Температура CPU",
            ["GPU Temperature"] = "Температура GPU",
            ["SSD Temperature"] = "Температура SSD",
            ["Battery Temperature"] = "Температура батареи",
            ["Warning"] = "Внимание",
            ["Some sensors are missing, fan runs at a safe speed"] = "Часть датчиков недоступна, вентилятор работает на безопасных оборотах",

            // Steam Controller
            ["Controller"] = "Контроллер",
            ["Controller Emulation"] = "Эмуляция контроллера",
            ["Disable to give the controller back to Steam or other tools"] = "Выключите, чтобы отдать контроллер Steam или другим программам",
            ["Active Profile"] = "Активный профиль",
            ["Behaviour"] = "Поведение",
            ["Default Profile"] = "Профиль по умолчанию",
            ["Profile used when going back to desktop"] = "Профиль при возврате на рабочий стол",
            ["Keep X360 Always Connected"] = "X360 всегда подключён",
            ["Only for games that do not like a disconnecting controller"] = "Только для игр, которые не любят отключение контроллера",
            ["DS4 Support"] = "Поддержка DS4",
            ["Treat Apps With Overlay As Games"] = "Приложения с оверлеем — это игры",
            ["Uses RivaTuner to detect games"] = "Определение игр через RivaTuner",
            ["On-Screen Keyboard"] = "Экранная клавиатура",
            ["Scroll Direction"] = "Направление прокрутки",
            ["Setup"] = "Настройка",
            ["Configure Steam integration"] = "Настроить работу со Steam",
            ["Back panel, haptics and advanced settings"] = "Задние кнопки, вибрация и расширенные настройки",
            ["Controller shortcuts reference"] = "Справка по сочетаниям кнопок",
            ["Stopped"] = "Остановлен",
            ["Disabled"] = "Отключено",
            ["Cannot send input"] = "Нельзя отправить ввод",
            ["ViGEmBus driver missing?"] = "Нет драйвера ViGEmBus?",

            // Settings page
            ["General"] = "Общие",
            ["Language"] = "Язык",
            ["Always On Top"] = "Поверх всех окон",
            ["Keep the menu above other windows and games"] = "Меню отображается поверх других окон и игр",
            ["Run On Windows Startup"] = "Автозапуск с Windows",
            ["Open settings folder"] = "Открыть папку с настройками",
            ["Tools"] = "Модули",
            ["Menu"] = "Меню",
            ["Open With Controller"] = "Кнопка вызова (геймпад)",
            ["Button that opens and closes the menu"] = "Кнопка, которая открывает и закрывает меню",
            ["Keyboard Shortcut"] = "Сочетание клавиш",
            ["This shortcut is used by another application"] = "Это сочетание занято другой программой",
            ["Block Other Input While Open"] = "Блокировать ввод в другие окна",
            ["Buttons pressed in the menu do not reach other windows. Shortcuts with Ctrl/Alt/Win still work"] = "Нажатия в меню не попадают в другие окна. Сочетания с Ctrl/Alt/Win работают",
            ["Steam reads the controller directly. Use Setup below and choose X360/DS4"] = "Steam читает контроллер напрямую. Нажмите «Настройка» и выберите X360/DS4",
            ["Close When Tapping Outside"] = "Закрывать при нажатии вне меню",
            ["Start RivaTuner Automatically"] = "Запускать RivaTuner автоматически",
            ["Starts RTSS when the overlay or the FPS limit needs it"] = "Запускает RTSS, когда он нужен оверлею или лимиту FPS",
            ["RivaTuner"] = "RivaTuner",
            ["Download RivaTuner"] = "Скачать RivaTuner",
            ["Application"] = "Приложение",
            ["Anti-Cheat Warnings"] = "Предупреждения об античите",
            ["Warn before features that need kernel access"] = "Предупреждать перед функциями с доступом к ядру",
            ["Open log files"] = "Открыть журналы",
            ["Project page"] = "Страница проекта",
            ["Version"] = "Версия",
            ["Exit Steam Deck Tools Menu"] = "Закрыть Steam Deck Tools Menu",

            // Buttons
            ["Open"] = "Открыть",
            ["Reset"] = "Сбросить",
            ["Start"] = "Запустить",
            ["Download"] = "Скачать",

            // Option values
            ["Yes"] = "Да",
            ["No"] = "Нет",
            ["On"] = "Вкл",
            ["Off"] = "Выкл",
            ["None"] = "Нет",
            ["Create New"] = "Создать",
            ["Save All"] = "Сохранить всё",
            ["Delete"] = "Удалить",
            ["Default"] = "Стандарт",
            ["Silent"] = "Тихий",
            ["Max"] = "Максимум",
            ["FPSWithBattery"] = "FPS + батарея",
            ["Minimal"] = "Минимум",
            ["Detail"] = "Подробно",
            ["Full"] = "Полный",
            ["Normal"] = "Обычные",
            ["Vivid"] = "Яркие",
            ["AspectRatio"] = "С пропорциями",
            ["FullPanel"] = "На весь экран",
            ["Centered"] = "По центру",
            ["Desktop"] = "Рабочий стол",
            ["DoNotShow"] = "Не показывать",
            ["WindowsTouch"] = "Сенсорная Windows",
            ["CTRL_WIN_O"] = "Ctrl+Win+O",
            ["DownScrollUp"] = "Вниз — прокрутка вверх",
            ["DownScrollDown"] = "Вниз — прокрутка вниз",
            ["QuickAccess"] = "«···» (нажатие)",
            ["QuickAccessHold"] = "«···» (удержание)",
            ["QuickAccessR1"] = "«···» + R1",
            ["L4R4"] = "L4 + R4",

            // Dialogs
            ["Steam Deck Tools Menu is already running."] = "Steam Deck Tools Menu уже запущен.",
            ["Press the menu button or keyboard shortcut to open it."] = "Нажмите кнопку вызова меню или сочетание клавиш.",
            ["Press \"...\" (Quick Access) on the Steam Deck or Alt+F11 to open the menu."] = "Нажмите «···» на Steam Deck или Alt+F11, чтобы открыть меню.",
            ["Steam configuration changed. You can start Steam now."] = "Настройки Steam изменены. Можно запускать Steam.",
            ["Steam configuration was not updated. Maybe Steam is open?"] = "Настройки Steam не изменены. Возможно, Steam открыт?",
        };
    }
}
