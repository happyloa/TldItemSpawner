using System;
using System.Collections.Generic;
using Il2Cpp;

namespace TldItemSpawner;

internal sealed class SettingsText
{
    internal const string Title = "TLDIS_Title";
    internal const string Open = "TLDIS_Open";
    internal const string OpenHelp = "TLDIS_OpenHelp";
    internal const string Language = "TLDIS_Language";
    internal const string LanguageHelp = "TLDIS_LanguageHelp";
    internal const string Interface = "TLDIS_Interface";
    internal const string Panel = "TLDIS_Panel";
    internal const string PanelHelp = "TLDIS_PanelHelp";
    internal const string Text = "TLDIS_Text";
    internal const string TextHelp = "TLDIS_TextHelp";
    private static readonly string[] Keys = { Title, Open, OpenHelp, Language, LanguageHelp, Interface, Panel, PanelHelp, Text, TextHelp };
    private static readonly Dictionary<SpawnerLanguage, string> Rows = new()
    {
        [SpawnerLanguage.English] = "Item Spawner|Open Item Spawner|Shortcut used during gameplay.|Menu language|Auto follows the game. Item names follow the game language.|Interface|Panel scale|Relative to the current resolution.|Text scale|Changes the size of text inside the panel.",
        [SpawnerLanguage.TraditionalChinese] = "物品生成器|開啟物品生成器|遊戲中的開啟按鍵。|選單語言|自動跟隨遊戲語言。物品名稱使用遊戲翻譯。|介面|介面縮放|以目前解析度的自動大小為基準。|文字縮放|調整面板內的文字大小。",
        [SpawnerLanguage.SimplifiedChinese] = "物品生成器|打开物品生成器|游戏中的打开快捷键。|菜单语言|自动跟随游戏语言。物品名称使用游戏翻译。|界面|界面缩放|以当前分辨率的自动大小为基准。|文字缩放|调整面板内的文字大小。",
        [SpawnerLanguage.German] = "Gegenstandsgenerator|Generator öffnen|Taste während des Spiels.|Menüsprache|Automatisch folgt dem Spiel. Gegenstandsnamen folgen der Spielsprache.|Oberfläche|Fenstergröße|Relativ zur aktuellen Auflösung.|Schriftgröße|Ändert die Schrift im Fenster.",
        [SpawnerLanguage.Russian] = "Генератор предметов|Открыть генератор|Клавиша во время игры.|Язык меню|Автоматически по языку игры. Названия предметов берутся из игры.|Интерфейс|Размер панели|Относительно текущего разрешения.|Размер текста|Меняет размер текста на панели.",
        [SpawnerLanguage.French] = "Générateur d’objets|Ouvrir le générateur|Raccourci utilisé en jeu.|Langue du menu|Auto suit le jeu. Les noms d’objets suivent la langue du jeu.|Interface|Taille du panneau|Relative à la résolution actuelle.|Taille du texte|Modifie la taille du texte dans le panneau.",
        [SpawnerLanguage.Japanese] = "アイテム生成|アイテム生成を開く|プレイ中に使用するショートカット。|メニュー言語|自動にするとゲームに従います。アイテム名にはゲームの翻訳を使います。|画面|画面の拡大率|現在の解像度に対する倍率。|文字の拡大率|画面内の文字の大きさを調整します。",
        [SpawnerLanguage.Korean] = "아이템 생성기|아이템 생성기 열기|플레이 중 사용하는 단축키.|메뉴 언어|자동은 게임 언어를 따릅니다. 아이템 이름은 게임 번역을 사용합니다.|인터페이스|패널 크기|현재 해상도에 따른 상대 크기입니다.|글자 크기|패널 안의 글자 크기를 조절합니다.",
        [SpawnerLanguage.Swedish] = "Föremålsgenerator|Öppna generatorn|Kortkommando under spelet.|Menyspråk|Auto följer spelet. Föremålsnamn följer spelets språk.|Gränssnitt|Panelstorlek|Relativt till aktuell upplösning.|Textstorlek|Ändrar textens storlek i panelen.",
        [SpawnerLanguage.Turkish] = "Eşya Üretici|Eşya Üreticiyi aç|Oyun sırasında kullanılan kısayol.|Menü dili|Otomatik seçim oyunu izler. Eşya adları oyunun dilini kullanır.|Arayüz|Panel boyutu|Mevcut çözünürlüğe göre.|Yazı boyutu|Panel içindeki yazının boyutunu değiştirir.",
        [SpawnerLanguage.Norwegian] = "Gjenstandsgenerator|Åpne generatoren|Hurtigtast under spilling.|Menyspråk|Auto følger spillet. Gjenstandsnavn følger spillets språk.|Grensesnitt|Panelstørrelse|I forhold til gjeldende oppløsning.|Tekststørrelse|Endrer tekststørrelsen i panelet.",
        [SpawnerLanguage.Spanish] = "Generador de objetos|Abrir el generador|Atajo durante la partida.|Idioma del menú|Auto sigue al juego. Los nombres de objetos siguen el idioma del juego.|Interfaz|Tamaño del panel|Relativo a la resolución actual.|Tamaño del texto|Cambia el tamaño del texto del panel.",
        [SpawnerLanguage.PortuguesePortugal] = "Gerador de objetos|Abrir o gerador|Atalho durante o jogo.|Idioma do menu|Auto segue o jogo. Os nomes dos objetos seguem o idioma do jogo.|Interface|Tamanho do painel|Relativo à resolução atual.|Tamanho do texto|Altera o tamanho do texto no painel.",
        [SpawnerLanguage.PortugueseBrazil] = "Gerador de objetos|Abrir o gerador|Atalho usado durante a partida.|Idioma do menu|Auto segue o jogo. Os nomes dos objetos seguem o idioma do jogo.|Interface|Tamanho do painel|Relativo à resolução atual.|Tamanho do texto|Altera o tamanho do texto no painel.",
        [SpawnerLanguage.Dutch] = "Voorwerpgenerator|Open de generator|Sneltoets tijdens het spelen.|Menutaal|Auto volgt het spel. Voorwerpnamen volgen de taal van het spel.|Interface|Paneelgrootte|Relatief aan de huidige resolutie.|Tekstgrootte|Past de tekstgrootte in het paneel aan.",
        [SpawnerLanguage.Finnish] = "Esinegeneraattori|Avaa generaattori|Pikanäppäin pelin aikana.|Valikon kieli|Auto seuraa peliä. Esineiden nimet käyttävät pelin kieltä.|Käyttöliittymä|Paneelin koko|Suhteessa nykyiseen resoluutioon.|Tekstin koko|Muuttaa paneelin tekstin kokoa.",
        [SpawnerLanguage.Italian] = "Generatore di oggetti|Apri il generatore|Scorciatoia durante la partita.|Lingua del menu|Auto segue il gioco. I nomi degli oggetti seguono la lingua del gioco.|Interfaccia|Dimensioni del pannello|Relative alla risoluzione attuale.|Dimensioni del testo|Cambia la dimensione del testo nel pannello.",
        [SpawnerLanguage.Polish] = "Generator przedmiotów|Otwórz generator|Skrót klawiszowy podczas gry.|Język menu|Auto podąża za grą. Nazwy przedmiotów korzystają z języka gry.|Interfejs|Rozmiar panelu|Względem bieżącej rozdzielczości.|Rozmiar tekstu|Zmienia rozmiar tekstu w panelu.",
        [SpawnerLanguage.Ukrainian] = "Генератор предметів|Відкрити генератор|Клавіша під час гри.|Мова меню|Авто використовує мову гри. Назви предметів беруться з гри.|Інтерфейс|Розмір панелі|Відносно поточної роздільності.|Розмір тексту|Змінює розмір тексту на панелі."
    };

    private IntPtr registered;

    internal void AddToGameTable()
    {
        StringTable table = Localization.s_CurrentLanguageStringTable;
        if (table == null || table.Pointer == registered || !table.IsInitialized())
            return;
        var languages = table.GetLanguages();
        if (languages == null || languages.Count == 0)
            return;
        registered = table.Pointer;

        var entries = new string[languages.Count][];
        for (int i = 0; i < entries.Length; i++)
            entries[i] = Rows[UiText.FromGameLanguage(languages[i])].Split('|');
        for (int i = 0; i < Keys.Length; i++)
        {
            if (table.DoesKeyExist(Keys[i]))
                continue;
            var entry = table.AddEntryForKey(Keys[i]);
            if (entry == null)
                continue;
            var text = new Il2CppSystem.Collections.Generic.List<string>();
            foreach (var row in entries)
                text.Add(row[i]);
            entry.m_Languages = text;
        }
    }
}
