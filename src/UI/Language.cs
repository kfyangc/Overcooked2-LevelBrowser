using System;
using System.Globalization;

internal enum Word
{
    OfficialLevels,
    Favorites,
    Locked,
    Score,
    Save,
    SharedLocalSaves,
    NotOwned,
    Select,
    Back,
    PinUnpin,
    ModeNormal,
    ModePractice,
    ModeSurvival,
    Current,
    Combo,
    Orders,
    Preview,
    Kitchens,
    MyFavorites,
    HostFavorites,
    DiyLevels,
    All,
    Time,
    Empty,
    HostSlotStars,
    ModePrefix,
    ChangeSave,
    MySave,
    PeerUnsynced,
    PeerNative,
    PeerReady,
    PeerPending,
    Preparing,
    ChangeChef,
    WaitingForSaves,
    WaitingForPlayer,
    ReadyWaiting,
    ConfirmYourSlot,
    FollowingHost,
    ChooseSave,
    WaitingForHost,
    PinCollection,
    Unpin,
    FavoriteAction,
    BackToCollections,
    ExitBrowserTitle,
    Exit,
    Cancel,
    ChooseToPlay,
    LocalSaves,
    Unreadable,
    EmptyCreate,
    NoScore,
    FavoriteHelp,
    NoMatchingLevelsLoaded,
    ModDependencies,
    ModDiyLevel,
    ModRuntime,
    ModFastInit,
    ModDisconnectFix,
    ModLevelBrowser,
    VersionLegend,
    Missing,
    ConfirmAgain,
    FilterLocal,
    FilterReady,
    FilterMissing,
    FilterVersion,
    FilterUnverified,
    FilterTeamOnly,
    TeamOnlyCard,
    LevelCount,
    OneLevel,
    LevelRatio,
    SearchLibraryHint,
    SearchCollectionHint,
    TotalLevels,
    MatchedLevels,
    NoMatchingLevels,
    WaitingForDiyLevel,
    NoMatchingCollections,
    Collections,
    HostMissing,
    BrowseLevels,
    MissingCollection,
    MissingKitchen,
    Syncing,
    VersionMismatch,
    CheckVersion,
    Unknown,
    NotReady,
    InvalidSetId,
    ErrorSaveChanged,
    ErrorSlotUnavailable,
    ErrorSaveAckMissing,
    ErrorPreviousUnavailable,
    LocalStars,
    BrowseFree,
    HideBrowser,
    ReturnBrowser,
    PicksAndFavorites,
    TeamPicks,
    Suggest,
    Sent,
    SuggestedBy,
    RandomLevel,
    Settings,
    Enabled,
    Disabled,
    RandomPick,
    RandomRange,
    SelectAll,
    SelectNone,
    EmptyRange,
    NoRandomLevel,
    HideLevels,
    HideLevel,
    LevelHidden,
    Undo,
    HiddenLevels,
    NoHiddenLevels,
    AllLevelsHidden,
    HideLevelsHint,
    ChoosePack,
    RestoreAll,
    ClearTeam,
    Count
}

internal static class Words
{
    internal const int LanguageCount = 12;

    // Column order follows SupportedLanguages in Assembly-CSharp:
    // 0:en, 1:fr, 2:it, 3:de, 4:es, 5:ru, 6:pt-BR, 7:pl, 8:zh-CN, 9:ja, 10:ko, 11:zh-TW
    static readonly string[][] Rows = {
        // OfficialLevels
        new[] { "Official levels", "Niveaux officiels", "Livelli ufficiali", "Offizielle Level", "Niveles oficiales", "Официальные уровни", "Fases oficiais", "Oficjalne poziomy", "官方关卡", "公式ステージ", "공식 스테이지", "官方關卡" },
        // Favorites
        new[] { "Favorites", "Favoris", "Preferiti", "Favoriten", "Favoritos", "Избранное", "Favoritos", "Ulubione", "收藏", "お気に入り", "즐겨찾기", "收藏" },
        // Locked
        new[] { "Locked", "Verrouillé", "Bloccato", "Gesperrt", "Bloqueado", "Закрыто", "Bloqueado", "Zablokowane", "锁定", "未解放", "잠김", "鎖定" },
        // Score
        new[] { "Score", "Score", "Punti", "Punkte", "Puntos", "Очки", "Pontos", "Punkty", "分数", "得点", "점수", "分數" },
        // Save
        new[] { "Save", "Sauve.", "Slot", "Slot", "Part.", "Слот", "Slot", "Zapis", "存档", "セーブ", "저장", "存檔" },
        // SharedLocalSaves
        new[] { "Shared local saves", "Sauvegardes locales partagées", "Salvataggi locali condivisi", "Lokale Spielstände geteilt", "Partidas locales comunes", "Общие сохранения", "Saves locais compartilhados", "Wspólne zapisy lokalne", "同机玩家共用存档", "ローカルセーブ共有", "로컬 저장 공유", "同機玩家共用存檔" },
        // NotOwned
        new[] { "Not owned", "Non acquis", "Non posseduto", "Nicht gekauft", "Sin comprar", "Не куплено", "Não adquirido", "Nie zakupiono", "未拥有", "未購入", "미보유", "未擁有" },
        // Select
        new[] { "Select", "Choisir", "Seleziona", "Auswählen", "Elegir", "Выбрать", "Selecionar", "Wybierz", "确认", "決定", "선택", "確認" },
        // Back
        new[] { "Back", "Retour", "Indietro", "Zurück", "Volver", "Назад", "Voltar", "Wróć", "返回", "戻る", "뒤로", "返回" },
        // PinUnpin
        new[] { "Pin / unpin", "Épingler", "Fissa", "Anheften", "Fijar", "Закрепить", "Fixar", "Przypnij", "置顶 / 取消", "ピン留め", "고정", "置頂 / 取消" },
        // ModeNormal
        new[] { "Normal", "Normal", "Normale", "Normal", "Normal", "Обычный", "Normal", "Normalny", "正常", "通常", "일반", "正常" },
        // ModePractice
        new[] { "Practice", "Entraînement", "Pratica", "Übung", "Práctica", "Практика", "Treino", "Trening", "练习", "練習", "연습", "練習" },
        // ModeSurvival
        new[] { "Survival", "Survie", "Sopravvivenza", "Überleben", "Supervivencia", "Выживание", "Sobrevivência", "Przetrwanie", "生存", "サバイバル", "생존", "生存" },
        // Current
        new[] { "Current", "Actuel", "Attuale", "Aktuell", "Actual", "Сейчас", "Atual", "Bieżący", "当前", "現在", "현재", "目前" },
        // Combo
        new[] { "Combo", "Combo", "Combo", "Kombo", "Combo", "Комбо", "Combo", "Kombinacja", "连击", "コンボ", "콤보", "連擊" },
        // Orders
        new[] { "Orders", "Commandes", "Ordini", "Bestellungen", "Pedidos", "Заказы", "Pedidos", "Zamówienia", "订单", "注文", "주문", "訂單" },
        // Preview
        new[] { "Preview", "Aperçu", "Anteprima", "Vorschau", "Vista previa", "Просмотр", "Prévia", "Podgląd", "预览", "プレビュー", "미리보기", "預覽" },
        // Kitchens
        new[] { "Kitchens", "Cuisines", "Cucine", "Küchen", "Cocinas", "Кухни", "Cozinhas", "Kuchnie", "厨房速选", "キッチン一覧", "주방 선택", "廚房速選" },
        // MyFavorites
        new[] { "Favorites", "Favoris", "Preferiti", "Favoriten", "Favoritos", "Избранное", "Favoritos", "Ulubione", "我的收藏", "お気に入り", "즐겨찾기", "我的收藏" },
        // HostFavorites
        new[] { "Host favorites", "Favoris de l’hôte", "Preferiti dell’host", "Host-Favoriten", "Favoritos del anfitrión", "Избранное хоста", "Favoritos do anfitrião", "Ulubione hosta", "房主收藏", "ホストのお気に入り", "호스트 즐겨찾기", "房主收藏" },
        // DiyLevels
        new[] { "DIY", "DIY", "DIY", "DIY", "DIY", "DIY", "DIY", "DIY", "DIY 关卡", "DIY", "DIY", "DIY 關卡" },
        // All
        new[] { "All", "Tous", "Tutti", "Alle", "Todos", "Все", "Todos", "Wszystkie", "全部", "すべて", "전체", "全部" },
        // Time
        new[] { "Time", "Temps", "Tempo", "Zeit", "Tiempo", "Время", "Tempo", "Czas", "时间", "タイム", "시간", "時間" },
        // Empty
        new[] { "Empty", "Vide", "Vuoto", "Leer", "Vacío", "Пусто", "Vazio", "Pusty", "空档", "空き", "비어 있음", "空檔" },
        // HostSlotStars
        new[] { "Host {0}    ★ {1}", "Hôte {0}    ★ {1}", "Host {0}    ★ {1}", "Host {0}    ★ {1}", "Host {0}    ★ {1}", "Хост {0}    ★ {1}", "Host {0}    ★ {1}", "Host {0}    ★ {1}", "房主档 {0}    ★ {1}", "ホスト {0}    ★ {1}", "호스트 {0}    ★ {1}", "房主檔 {0}    ★ {1}" },
        // ModePrefix
        new[] { "Mode  {0}", "Mode  {0}", "Modalità  {0}", "Modus  {0}", "Modo  {0}", "Режим  {0}", "Modo  {0}", "Tryb  {0}", "模式  {0}", "モード  {0}", "모드  {0}", "模式  {0}" },
        // ChangeSave
        new[] { "Change save", "Changer slot", "Cambia slot", "Slot ändern", "Cambiar slot", "Сменить слот", "Trocar slot", "Zmień zapis", "切换存档", "セーブ変更", "저장 변경", "切換存檔" },
        // MySave
        new[] { "My save {0}", "Mon slot {0}", "Mio slot {0}", "Mein Slot {0}", "Mi slot {0}", "Мой слот {0}", "Meu slot {0}", "Mój zapis {0}", "本机存档 {0}", "自分のセーブ {0}", "내 저장 {0}", "本機存檔 {0}" },
        // PeerUnsynced
        new[] { "Sync?", "Sync ?", "Sync?", "Sync?", "Sync?", "Синхр?", "Sync?", "Sync?", "未同步", "未同期", "미동기화", "未同步" },
        // PeerNative
        new[] { "Native", "Natif", "Base", "Basis", "Base", "Обычн.", "Base", "Oryg.", "原版", "標準", "기본", "原版" },
        // PeerReady
        new[] { "OK", "OK", "OK", "OK", "OK", "ОК", "OK", "OK", "就绪", "準備OK", "준비", "就緒" },
        // PeerPending
        new[] { "…", "…", "…", "…", "…", "…", "…", "…", "待定", "待機", "대기", "待定" },
        // Preparing
        new[] { "Preparing", "Préparation", "Preparazione", "Vorbereitung", "Preparando", "Подготовка", "Preparando", "Przygotowanie", "正在准备", "準備中", "준비 중", "正在準備" },
        // ChangeChef
        new[] { "Change chef", "Changer de chef", "Cambia chef", "Koch wechseln", "Cambiar chef", "Сменить повара", "Trocar chef", "Zmień kucharza", "换厨师", "シェフ変更", "요리사 변경", "更換廚師" },
        // WaitingForSaves
        new[] { "Waiting for players to choose saves", "En attente des sauvegardes", "In attesa dei salvataggi", "Warte auf Spielstandauswahl", "Esperando selección de partida", "Ждём выбора сохранений", "Aguardando escolha de jogo salvo", "Oczekiwanie na wybór zapisów", "等待其他玩家选择存档", "他のプレイヤーのセーブ選択待ち", "다른 플레이어의 저장 슬롯 선택 대기 중", "等待其他玩家選擇存檔" },
        // WaitingForPlayer
        new[] { "Waiting for {0}P", "Attente {0}P", "Attesa {0}P", "Warte auf {0}P", "Esperando a {0}P", "Ждём {0}P", "Aguardando {0}P", "Czekanie na {0}P", "等待 {0}P", "{0}P 待機中", "{0}P 대기 중", "等待 {0}P" },
        // ReadyWaiting
        new[] { "Ready · Waiting", "Prêt · En attente", "Pronto · In attesa", "Bereit · Warten", "Listo · Esperando", "Готов · Ожидание", "Pronto · Aguardando", "Gotowy · Czekanie", "已准备，等待房主", "準備完了・ホスト待ち", "준비 완료 · 호스트 대기", "已準備，等待房主" },
        // ConfirmYourSlot
        new[] { "Confirm your slot", "Confirmez votre slot", "Conferma il tuo slot", "Slot bestätigen", "Confirma tu slot", "Подтвердите слот", "Confirme seu slot", "Potwierdź zapis", "请确认自己的存档", "セーブを選択してください", "저장을 확인하세요", "請確認自己的存檔" },
        // FollowingHost
        new[] { "Following host", "Suit l'hôte", "Segue l'host", "Folgt Host", "Siguiendo al host", "За хостом", "Seguindo host", "Za hostem", "跟随房主", "ホストに追従中", "호스트 따라가는 중", "跟隨房主" },
        // ChooseSave
        new[] { "Choose save", "Choisir un slot", "Scegli slot", "Spielstand wählen", "Elegir partida", "Выбрать слот", "Escolher save", "Wybierz zapis", "选择存档", "セーブ選択", "저장 선택", "選擇存檔" },
        // WaitingForHost
        new[] { "Waiting for host", "Attente de l'hôte", "Attesa dell'host", "Warte auf Host", "Esperando al host", "Ожидание хоста", "Aguardando host", "Czekanie na hosta", "等待房主", "ホストを待機中", "호스트 대기 중", "等待房主" },
        // PinCollection
        new[] { "Pin collection", "Épingler", "Fissa raccolta", "Anheften", "Fijar colección", "Закрепить набор", "Fixar coleção", "Przypnij pakiet", "置顶关卡集", "ピン留め", "컬렉션 고정", "置頂關卡集" },
        // Unpin
        new[] { "Unpin", "Détacher", "Rimuovi", "Lösen", "Desfijar", "Открепить", "Desafixar", "Odepnij", "取消置顶", "ピン解除", "고정 해제", "取消置頂" },
        // FavoriteAction
        new[] { "Favorite", "Favori", "Preferito", "Favorit", "Favorito", "В избранное", "Favoritar", "Ulubiony", "收藏", "お気に入り", "즐겨찾기", "收藏" },
        // BackToCollections
        new[] { "Back to collections", "Retour aux collections", "Torna alle raccolte", "Zu Sammlungen", "Volver a colecciones", "К наборам", "Voltar às coleções", "Powrót do pakietów", "返回关卡集", "コレクションへ戻る", "컬렉션으로 돌아가기", "返回關卡集" },
        // ExitBrowserTitle
        new[] { "Exit browser?", "Quitter la sélection ?", "Uscire dalla selezione?", "Auswahl verlassen?", "¿Salir del selector?", "Выйти из выбора?", "Sair do seletor?", "Wyjść z wyboru?", "退出选关？", "ステージ選択を終了？", "스테이지 선택을 나갈까요?", "退出選關？" },
        // Exit
        new[] { "Exit", "Quitter", "Esci", "Beenden", "Salir", "Выйти", "Sair", "Wyjdź", "退出", "終了", "나가기", "退出" },
        // Cancel
        new[] { "Cancel", "Annuler", "Annulla", "Abbrechen", "Cancelar", "Отмена", "Cancelar", "Anuluj", "取消", "キャンセル", "취소", "取消" },
        // ChooseToPlay
        new[] { "Choose to play", "Choisir pour jouer", "Scegli per giocare", "Zum Spielen wählen", "Elige para jugar", "Выберите для игры", "Escolha para jogar", "Wybierz, aby grać", "选档后开始", "セーブを選んで開始", "저장 선택 후 시작", "選檔後開始" },
        // LocalSaves
        new[] { "Local saves", "Sauvegardes locales", "Salvataggi locali", "Lokale Spielstände", "Partidas locales", "Локальные слоты", "Saves locais", "Zapisy lokalne", "本机存档", "ローカルセーブ", "로컬 저장", "本機存檔" },
        // Unreadable
        new[] { "Unreadable", "Illisible", "Illeggibile", "Unlesbar", "Ilegible", "Нечитаемо", "Ilegível", "Nieczytelny", "不可读取", "読み込み不可", "읽을 수 없음", "無法讀取" },
        // EmptyCreate
        new[] { "Empty · Create", "Vide · Créer", "Vuoto · Crea", "Leer · Erstellen", "Vacío · Crear", "Пусто · Создать", "Vazio · Criar", "Pusty · Utwórz", "空档 · 新建", "空き・新規作成", "비어 있음 · 새로 만들기", "空檔 · 新建" },
        // NoScore
        new[] { "No score", "Aucun score", "Nessun punteggio", "Keine Punkte", "Sin puntuación", "Нет счёта", "Sem pontuação", "Brak wyniku", "暂无成绩", "記録なし", "기록 없음", "暫無成績" },
        // FavoriteHelp
        new[] { "Click a heart or press {0} to add a level", "Cliquez sur un cœur ou appuyez sur {0} pour ajouter un niveau", "Clicca sul cuore o premi {0} per aggiungere un livello", "Herz anklicken oder {0} drücken, um ein Level hinzuzufügen", "Haz clic en un corazón o pulsa {0} para añadir un nivel", "Нажмите на сердце или {0}, чтобы добавить уровень", "Clique no coração ou pressione {0} para favoritar uma fase", "Kliknij serce lub naciśnij {0}, aby dodać poziom", "点击爱心或按 {0} 收藏关卡", "ハートをクリックするか {0} でステージを登録", "하트를 클릭하거나 {0} 키로 스테이지 즐겨찾기", "點擊愛心或按 {0} 收藏關卡" },
        // NoMatchingLevelsLoaded
        new[] { "No matching levels loaded", "Aucun niveau correspondant chargé", "Nessun livello corrispondente caricato", "Keine passenden Level geladen", "No hay niveles coincidentes cargados", "Подходящие уровни не загружены", "Nenhuma fase correspondente carregada", "Brak załadowanych pasujących poziomów", "没有匹配的已加载关卡", "一致する読み込み済みステージがありません", "일치하는 불러온 스테이지가 없습니다", "沒有符合的已載入關卡" },
        // ModDependencies
        new[] { "Dependencies", "Prérequis", "Requisiti", "Abhängigkeiten", "Requisitos", "Зависимости", "Requisitos", "Zależności", "依赖", "前提", "필수 모드", "依賴" },
        // Compact forms of the manager's localized names for the version table.
        // ModDiyLevel
        new[] { "Custom Levels", "Niveaux perso.", "Livelli pers.", "Eigene Level", "Niveles personalizados", "Свои уровни", "Fases personalizadas", "Własne poziomy", "自定义关卡", "カスタムレベル", "커스텀 레벨", "自訂關卡" },
        // ModRuntime
        new[] { "Web Runtime", "Exécution Web", "Runtime Web", "Web-Laufzeit", "Entorno web", "Веб-среда", "Ambiente web", "Środowisko Web", "Web 前置", "Web ランタイム", "Web 런타임", "Web 前置" },
        // ModFastInit
        new[] { "Faster Loading", "Chargement accéléré", "Caricamento rapido", "Schnellladen", "Carga rápida", "Быстрая загрузка", "Carga rápida", "Szybsze ładowanie", "快速载入", "高速読み込み", "로딩 가속", "快速載入" },
        // ModDisconnectFix
        new[] { "Disconnect Fix", "Correctif déconnexion", "Fix disconnessione", "Abbruchfix", "Corrección de desconexión", "Исправление отключений", "Correção de desconexão", "Poprawka rozłączeń", "掉线修复", "切断修正", "연결 끊김 수정", "斷線修復" },
        // ModLevelBrowser
        new[] { "Level Browser", "Sélecteur", "Selettore", "Level-Auswahl", "Selector", "Выбор уровней", "Seletor", "Wybór poziomów", "厨房速选", "キッチン一覧", "주방 선택", "廚房速選" },
        // VersionLegend
        new[] { "Amber = different    Red = missing    ? = unknown", "Jaune = différent    Rouge = absent    ? = inconnu", "Giallo = diverso    Rosso = mancante    ? = ignoto", "Gelb = anders    Rot = fehlt    ? = unbekannt", "Ámbar = distinto    Rojo = falta    ? = desconocido", "Жёлт. = разная    Красн. = нет    ? = неизвестно", "Âmbar = diferente    Verm. = ausente    ? = desconhecido", "Żółty = inna    Czerw. = brak    ? = nieznana", "黄色  版本不同     红色  未安装     ?  未上报", "黄 = バージョン違い    赤 = 未導入    ? = 不明", "노랑 = 버전 다름    빨강 = 미설치    ? = 미확인", "黃色  版本不同     紅色  未安裝     ?  未回報" },
        // Missing
        new[] { "Missing", "Absent", "Mancante", "Fehlt", "Falta", "Нет", "Ausente", "Brak", "未安装", "未導入", "미설치", "未安裝" },
        // ConfirmAgain
        new[] { "{0} · Confirm again", "{0} · Confirmer encore", "{0} · Conferma di nuovo", "{0} · Erneut bestätigen", "{0} · Confirma otra vez", "{0} · Подтвердите снова", "{0} · Confirme de novo", "{0} · Potwierdź ponownie", "{0} · 再次确认继续", "{0}・もう一度決定で続行", "{0} · 다시 확인하여 계속", "{0} · 再次確認繼續" },
        // FilterLocal
        new[] { "Local", "Local", "Locale", "Lokal", "Local", "Локально", "Local", "Lokalne", "本地", "ローカル", "로컬", "本地" },
        // FilterReady
        new[] { "Ready", "Prêt", "Pronto", "Bereit", "Listo", "Готово", "Pronto", "Gotowe", "全员可玩", "全員プレイ可", "전원 가능", "全員可玩" },
        // FilterMissing
        new[] { "Missing", "Manquant", "Mancanti", "Fehlend", "Faltantes", "Отсутств.", "Ausentes", "Brakujące", "缺包", "パック不足", "팩 누락", "缺包" },
        // FilterVersion
        new[] { "Version", "Version", "Versione", "Version", "Versión", "Версия", "Versão", "Wersja", "版本异常", "バージョン", "버전 이상", "版本異常" },
        // FilterUnverified
        new[] { "Unverified", "Non vérifié", "Non verificato", "Ungeprüft", "Sin verificar", "Не проверено", "Não verificado", "Niesprawdzone", "待确认", "未確認", "미확인", "待確認" },
        // FilterTeamOnly
        new[] { "Team only", "Équipe seul.", "Solo squadra", "Nur Team", "Solo equipo", "Только команда", "Só equipe", "Tylko zespół", "队友独有", "仲間のみ", "팀원만 보유", "隊友獨有" },
        // TeamOnlyCard
        new[] { "Team only", "Équipe seulement", "Solo squadra", "Nur im Team", "Solo equipo", "Только у команды", "Só na equipe", "Tylko w zespole", "仅队友安装", "仲間のみ導入", "팀원만 설치됨", "僅隊友安裝" },
        // LevelCount
        new[] { "{0} levels", "{0} niveaux", "{0} livelli", "{0} Level", "{0} niveles", "{0} ур.", "{0} fases", "{0} poz.", "{0} 关", "{0} ステージ", "{0} 스테이지", "{0} 關" },
        // OneLevel
        new[] { "{0} level", "{0} niveau", "{0} livello", "{0} Level", "{0} nivel", "{0} уровень", "{0} fase", "{0} poziom", "{0} 关", "{0} ステージ", "{0} 스테이지", "{0} 關" },
        // LevelRatio
        new[] { "{0} / {1} levels", "{0} / {1} niveaux", "{0} / {1} livelli", "{0} / {1} Level", "{0} / {1} niveles", "{0} / {1} ур.", "{0} / {1} fases", "{0} / {1} poz.", "{0} / {1} 关", "{0} / {1} ステージ", "{0} / {1} 스테이지", "{0} / {1} 關" },
        // SearchLibraryHint
        new[] { "Search levels, packs or authors", "Rechercher niveaux, packs ou auteurs", "Cerca livelli, raccolte o autori", "Level, Pakete oder Autoren suchen", "Buscar niveles, colecciones o autores", "Поиск уровней, наборов или авторов", "Buscar fases, coleções ou autores", "Szukaj poziomów, pakietów lub autorów", "搜索关卡、关卡集或作者", "ステージ・パック・作者を検索", "스테이지, 팩 또는 제작자 검색", "搜尋關卡、關卡集或作者" },
        // SearchCollectionHint
        new[] { "Search this collection", "Rechercher dans cette collection", "Cerca in questa raccolta", "In dieser Sammlung suchen", "Buscar en esta colección", "Поиск в этом наборе", "Buscar nesta coleção", "Szukaj w tym pakiecie", "搜索当前关卡集", "このコレクションを検索", "이 컬렉션에서 검색", "搜尋目前關卡集" },
        // TotalLevels
        new[] { "{0} levels", "{0} niveaux", "{0} livelli", "{0} Level", "{0} niveles", "{0} уровней", "{0} fases", "{0} poziomów", "共 {0} 关", "全 {0} ステージ", "총 {0} 스테이지", "共 {0} 關" },
        // MatchedLevels
        new[] { "{0} / {1} levels", "{0} / {1} niveaux", "{0} / {1} livelli", "{0} / {1} Level", "{0} / {1} niveles", "{0} / {1} уровней", "{0} / {1} fases", "{0} / {1} poziomów", "匹配 {0} / {1} 关", "一致 {0} / {1} ステージ", "일치 {0} / {1} 스테이지", "符合 {0} / {1} 關" },
        // NoMatchingLevels
        new[] { "No matching levels", "Aucun niveau correspondant", "Nessun livello corrispondente", "Keine passenden Level", "No hay niveles coincidentes", "Подходящих уровней нет", "Nenhuma fase correspondente", "Brak pasujących poziomów", "没有匹配的关卡", "一致するステージがありません", "일치하는 스테이지가 없습니다", "沒有符合的關卡" },
        // WaitingForDiyLevel
        new[] { "DIYLevel is preparing levels. Please wait…", "DIYLevel prépare les niveaux. Veuillez patienter…", "DIYLevel sta preparando i livelli. Attendi…", "DIYLevel bereitet die Level vor. Bitte warten…", "DIYLevel está preparando los niveles. Espera un momento…", "DIYLevel готовит уровни. Подождите…", "O DIYLevel está preparando as fases. Aguarde…", "DIYLevel przygotowuje poziomy. Poczekaj…", "DIYLevel 正在准备关卡，请稍候…", "DIYLevel がステージを準備しています。お待ちください…", "DIYLevel에서 스테이지를 준비 중입니다. 잠시만 기다려 주세요…", "DIYLevel 正在準備關卡，請稍候…" },
        // NoMatchingCollections
        new[] { "No matching collections", "Aucune collection correspondante", "Nessuna raccolta corrispondente", "Keine passenden Sammlungen", "No hay colecciones coincidentes", "Подходящих наборов нет", "Nenhuma coleção correspondente", "Brak pasujących pakietów", "没有匹配的关卡集", "一致するコレクションがありません", "일치하는 컬렉션이 없습니다", "沒有符合的關卡集" },
        // Collections
        new[] { "Collections", "Collections", "Raccolte", "Sammlungen", "Colecciones", "Наборы", "Coleções", "Pakiety", "关卡集", "コレクション", "컬렉션", "關卡集" },
        // HostMissing
        new[] { "Host missing", "Absent chez l'hôte", "Assente sull'host", "Fehlt beim Host", "Falta en el host", "Нет у хоста", "Ausente no host", "Brak u hosta", "房主未安装", "ホスト未導入", "호스트 미설치", "房主未安裝" },
        // BrowseLevels
        new[] { "Browse levels", "Parcourir les niveaux", "Sfoglia livelli", "Level durchsuchen", "Ver niveles", "Открыть уровни", "Ver fases", "Przeglądaj poziomy", "浏览关卡", "ステージを見る", "스테이지 보기", "瀏覽關卡" },
        // MissingCollection
        new[] { "Missing", "Pack manquant", "Raccolta mancante", "Paket fehlt", "Falta colección", "Нет набора", "Falta coleção", "Brak pakietu", "缺少关卡集", "パック未導入", "컬렉션 없음", "缺少關卡集" },
        // MissingKitchen
        new[] { "Missing level", "Niveau manquant", "Livello mancante", "Level fehlt", "Falta el nivel", "Нет уровня", "Falta a fase", "Brak poziomu", "缺少关卡", "ステージ未導入", "스테이지 없음", "缺少關卡" },
        // Syncing
        new[] { "Syncing", "Synchro...", "Sincronizzazione", "Synchronisiere", "Sincronizando", "Синхронизация", "Sincronizando", "Synchronizacja", "同步中", "同期中", "동기화 중", "同步中" },
        // VersionMismatch
        new[] { "Version mismatch", "Version différente", "Versione diversa", "Versionskonflikt", "Versión distinta", "Разные версии", "Versão diferente", "Różne wersje", "版本不同", "バージョン不一致", "버전 불일치", "版本不同" },
        // CheckVersion
        new[] { "Check version", "Vérifier version", "Controlla versione", "Version prüfen", "Revisar versión", "Проверьте версию", "Verificar versão", "Sprawdź wersję", "版本异常", "バージョン異常", "버전 확인 필요", "版本異常" },
        // Unknown
        new[] { "Unknown", "Inconnu", "Sconosciuto", "Unbekannt", "Desconocido", "Неизвестно", "Desconhecido", "Nieznane", "未确认", "未確認", "미확인", "未確認" },
        // NotReady
        new[] { "Not ready", "Pas prêt", "Non pronto", "Nicht bereit", "No listo", "Не готово", "Não pronto", "Niegotowe", "尚未就绪", "準備未完了", "준비 안 됨", "尚未就緒" },
        // InvalidSetId
        new[] { "Invalid UID or baseUID", "UID ou baseUID invalide", "UID o baseUID non valido", "UID oder baseUID ungültig", "UID o baseUID no válido", "Неверный UID или baseUID", "UID ou baseUID inválido", "Błędny UID lub baseUID", "UID 或 baseUID 无效", "UID または baseUID が無効", "UID 또는 baseUID 오류", "UID 或 baseUID 無效" },
        // ErrorSaveChanged
        new[] { "Save changed. Creation stopped. Cancel and select the slot again.", "La sauvegarde a changé. Création annulée. Annulez et choisissez à nouveau le slot.", "Il salvataggio è cambiato. Creazione interrotta. Annulla e seleziona di nuovo lo slot.", "Spielstand geändert. Erstellung gestoppt. Abbrechen und Slot erneut wählen.", "La partida cambió. Creación detenida. Cancela y vuelve a elegir el slot.", "Сохранение изменилось. Создание отменено. Отмените и выберите слот заново.", "O save mudou. Criação interrompida. Cancele e selecione o slot novamente.", "Zapis uległ zmianie. Tworzenie przerwane. Anuluj i wybierz zapis ponownie.", "存档已变化，已停止新建。请取消并重新选档。", "セーブが変更されたため作成を中止しました。キャンセルして選び直してください。", "저장 파일이 변경되어 생성을 중단했습니다. 취소하고 다시 선택하세요.", "存檔已變更，已停止新建。請取消並重新選檔。" },
        // ErrorSlotUnavailable
        new[] { "Slot unavailable. Confirm in the game dialog.", "Slot indisponible. Confirmez dans la fenêtre du jeu.", "Slot non disponibile. Conferma nella finestra di gioco.", "Slot nicht verfügbar. Im Spieldialog bestätigen.", "Slot no disponible. Confirma en la ventana del juego.", "Слот недоступен. Подтвердите в окне игры.", "Slot indisponível. Confirme na janela do jogo.", "Zapis niedostępny. Potwierdź w oknie gry.", "自动选档未完成，请在原版窗口确认", "自動選択に失敗しました。ゲーム側の画面で確認してください。", "자동 선택에 실패했습니다. 게임 창에서 확인하세요.", "自動選檔未完成，請在原版視窗確認" },
        // ErrorSaveAckMissing
        new[] { "Save acknowledgement missing. Returned to the map for native saving.", "Confirmation de sauvegarde manquante. Retour sur la carte pour sauvegarder.", "Conferma salvataggio mancante. Ritorno alla mappa per il salvataggio nativo.", "Speicherbestätigung fehlt. Zurück zur Karte zum regulären Speichern.", "Falta confirmación de guardado. Vuelta al mapa para guardar normalmente.", "Нет подтверждения сохранения. Возврат на карту для обычного сохранения.", "Confirmação de save ausente. Retorno ao mapa para salvamento nativo.", "Brak potwierdzenia zapisu. Powrót na mapę w celu zapisania gry.", "未收齐存档确认，已返回原版地图保存。", "セーブ確認が揃わなかったため、マップに戻って通常保存します。", "저장 확인이 완료되지 않아 기본 저장을 위해 맵으로 돌아갔습니다.", "未收齊存檔確認，已返回原版地圖儲存。" },
        // ErrorPreviousUnavailable
        new[] { "Previous kitchen unavailable. Select another kitchen.", "Cuisine précédente indisponible. Choisissez une autre cuisine.", "Cucina precedente non disponibile. Seleziona un'altra cucina.", "Vorherige Küche nicht verfügbar. Wähle eine andere Küche.", "Cocina anterior no disponible. Elige otra cocina.", "Предыдущая кухня недоступна. Выберите другую кухню.", "Cozinha anterior indisponível. Selecione outra cozinha.", "Poprzednia kuchnia niedostępna. Wybierz inną kuchnię.", "找不到上次选择的关卡，请重新选择。", "前回のステージが見つかりません。別のステージを選んでください。", "이전에 선택한 스테이지를 찾을 수 없습니다. 다른 스테이지를 선택하세요.", "找不到上次選擇的關卡，請重新選擇。" },
        // LocalStars
        new[] { "Save {0} ★ {1}", "Sauve. {0} ★ {1}", "Slot {0} ★ {1}", "Slot {0} ★ {1}", "Part. {0} ★ {1}", "Слот {0} ★ {1}", "Save {0} ★ {1}", "Zapis {0} ★ {1}", "本机档 {0} ★ {1}", "セーブ {0} ★ {1}", "저장 {0} ★ {1}", "本機檔 {0} ★ {1}" },
        // BrowseFree
        new[] { "Browse freely", "Explorer librement", "Esplora liberamente", "Frei stöbern", "Explorar libremente", "Свободный просмотр", "Explorar livremente", "Przeglądaj swobodnie", "自由浏览", "自由に見る", "자유 탐색", "自由瀏覽" },
        // HideBrowser
        new[] { "Hide browser", "Masquer la liste", "Nascondi elenco", "Ausblenden", "Ocultar lista", "Скрыть список", "Ocultar lista", "Ukryj listę", "隐藏速选", "一覧を隠す", "목록 숨기기", "隱藏速選" },
        // ReturnBrowser
        new[] { "Return to kitchens", "Revoir les cuisines", "Torna alle cucine", "Zurück zur Auswahl", "Volver a cocinas", "К списку кухонь", "Voltar às cozinhas", "Wróć do kuchni", "返回速选", "キッチン一覧に戻る", "주방 목록으로", "返回速選" },
        // PicksAndFavorites
        new[] { "Favorites & picks", "Favoris et suggestions", "Preferiti e proposte", "Favoriten & Tipps", "Favoritos y sugerencias", "Избранное и советы", "Favoritos e sugestões", "Ulubione i propozycje", "收藏与推荐", "お気に入りと提案", "즐겨찾기와 추천", "收藏與推薦" },
        // TeamPicks
        new[] { "Team picks", "Suggestions de l’équipe", "Proposte del gruppo", "Teamvorschläge", "Sugerencias del equipo", "Советы команды", "Sugestões da equipe", "Propozycje drużyny", "队友推荐", "仲間のおすすめ", "팀원 추천", "隊友推薦" },
        // Suggest
        new[] { "Suggest to host", "Proposer à l’hôte", "Proponi all’host", "Host vorschlagen", "Sugerir al anfitrión", "Предложить хосту", "Sugerir ao anfitrião", "Zaproponuj gospodarzowi", "推荐给房主", "ホストに提案", "호스트에게 추천", "推薦給房主" },
        // Sent
        new[] { "Sent", "Envoyé", "Inviato", "Gesendet", "Enviado", "Отправлено", "Enviado", "Wysłano", "已推荐", "提案済み", "추천 완료", "已推薦" },
        // SuggestedBy
        new[] { "Suggested by {0}", "Proposé par {0}", "Proposta di {0}", "Tipp von {0}", "Sugerencia de {0}", "Совет от {0}", "Sugestão de {0}", "Proponuje {0}", "{0} 推荐", "{0} のおすすめ", "{0} 추천", "{0} 推薦" },
        // RandomLevel
        new[] { "Start random level", "Lancer au hasard", "Avvia livello casuale", "Zufallslevel starten", "Jugar al azar", "Играть наугад", "Jogar fase aleatória", "Graj losowo", "随机开局", "ランダム開始", "무작위 시작", "隨機開局" },
        // Settings
        new[] { "Settings", "Paramètres", "Impostazioni", "Einstellungen", "Ajustes", "Настройки", "Configurações", "Ustawienia", "设置", "設定", "설정", "設定" },
        // Enabled
        new[] { "On", "Activé", "Sì", "Ein", "Sí", "Вкл.", "Ligado", "Wł.", "开启", "オン", "켜짐", "開啟" },
        // Disabled
        new[] { "Off", "Désactivé", "No", "Aus", "No", "Выкл.", "Desligado", "Wył.", "关闭", "オフ", "꺼짐", "關閉" },
        // RandomPick
        new[] { "Pick random level", "Tirer au sort", "Estrai livello", "Level auslosen", "Sortear nivel", "Выбрать случайно", "Sortear fase", "Losuj poziom", "随机选关", "ランダム選択", "무작위 선택", "隨機選關" },
        // RandomRange
        new[] { "Level pool", "Packs à inclure", "Raccolte incluse", "Levelauswahl", "Packs incluidos", "Наборы уровней", "Pacotes incluídos", "Zestawy do losowania", "随机范围", "抽選対象", "추첨 범위", "隨機範圍" },
        // SelectAll
        new[] { "Select all", "Tout cocher", "Seleziona tutto", "Alle auswählen", "Seleccionar todo", "Выбрать всё", "Selecionar tudo", "Zaznacz wszystko", "全选", "すべて選択", "전체 선택", "全選" },
        // SelectNone
        new[] { "Clear all", "Tout décocher", "Deseleziona tutto", "Auswahl löschen", "Deseleccionar todo", "Снять выбор", "Desmarcar tudo", "Odznacz wszystko", "清空", "すべて解除", "전체 해제", "清空" },
        // EmptyRange
        new[] { "Select at least one pack", "Cochez au moins un pack", "Seleziona almeno una raccolta", "Mindestens ein Paket auswählen", "Selecciona al menos un pack", "Выберите хотя бы один набор", "Selecione ao menos um pacote", "Wybierz co najmniej jeden zestaw", "请至少选择一个关卡集", "1つ以上選択してください", "최소 한 세트를 선택하세요", "請至少選擇一個關卡集" },
        // NoRandomLevel
        new[] { "No eligible levels in this pool", "Aucun niveau disponible", "Nessun livello disponibile", "Kein passendes Level verfügbar", "No hay niveles disponibles", "Нет доступных уровней", "Nenhuma fase disponível", "Brak dostępnych poziomów", "当前范围内没有可抽取的关卡", "対象ステージがありません", "선택한 범위에 가능한 레벨이 없습니다", "目前範圍內沒有可抽取的關卡" },
        // HideLevels
        new[] { "Hide levels", "Masquer des niveaux", "Nascondi livelli", "Level ausblenden", "Ocultar niveles", "Скрыть уровни", "Ocultar fases", "Ukryj poziomy", "隐藏关卡", "ステージを非表示", "스테이지 숨기기", "隱藏關卡" },
        // HideLevel
        new[] { "Hide level", "Masquer", "Nascondi", "Ausblenden", "Ocultar", "Скрыть", "Ocultar fase", "Ukryj poziom", "隐藏关卡", "非表示", "스테이지 숨기기", "隱藏關卡" },
        // LevelHidden
        new[] { "Hid “{0}”", "« {0} » masqué", "«{0}» nascosto", "„{0}“ ausgeblendet", "Se ocultó «{0}»", "Уровень «{0}» скрыт", "Fase “{0}” oculta", "Ukryto „{0}”", "已隐藏「{0}」", "「{0}」を非表示にしました", "{0} 숨김", "已隱藏「{0}」" },
        // Undo
        new[] { "Undo", "Annuler", "Annulla", "Rückgängig", "Deshacer", "Отменить", "Desfazer", "Cofnij", "撤销", "元に戻す", "실행 취소", "復原" },
        // HiddenLevels
        new[] { "Hidden", "Masqués", "Nascosti", "Ausgeblendet", "Ocultos", "Скрытые", "Ocultas", "Ukryte", "已隐藏", "非表示", "숨김", "已隱藏" },
        // NoHiddenLevels
        new[] { "No hidden levels", "Aucun niveau masqué", "Nessun livello nascosto", "Keine ausgeblendeten Level", "No hay niveles ocultos", "Нет скрытых уровней", "Nenhuma fase oculta", "Brak ukrytych poziomów", "还没有隐藏任何关卡", "非表示のステージはありません", "숨긴 스테이지가 없습니다", "尚未隱藏任何關卡" },
        // AllLevelsHidden
        new[] { "All levels hidden. Restore in Settings → Hide levels.", "Tout est masqué. Ouvrez Paramètres → Masquer des niveaux.", "Tutti nascosti. Apri Impostazioni → Nascondi livelli.", "Alle ausgeblendet. Öffne Einstellungen → Level ausblenden.", "Todos ocultos. Ve a Ajustes → Ocultar niveles.", "Все уровни скрыты. Откройте Настройки → Скрыть уровни.", "Todas ocultas. Abra Configurações → Ocultar fases.", "Wszystkie ukryte. Otwórz Ustawienia → Ukryj poziomy.", "关卡已全部隐藏，可在「设置 → 隐藏关卡」中恢复。", "すべて非表示です。「設定 → ステージを非表示」で戻せます。", "모든 스테이지가 숨겨졌습니다. 설정 → 스테이지 숨기기에서 복원하세요.", "關卡已全部隱藏，可在「設定 → 隱藏關卡」中恢復。" },
        // HideLevelsHint
        new[] { "Checked levels are hidden and excluded from random picks.", "Les niveaux cochés sont masqués et exclus du tirage au sort.", "I livelli selezionati vengono nascosti ed esclusi dal sorteggio.", "Markierte Level werden ausgeblendet und von der Zufallsauswahl ausgeschlossen.", "Los niveles marcados se ocultan y se excluyen del sorteo.", "Отмеченные уровни скрыты и не участвуют в случайном выборе.", "As fases marcadas ficam ocultas e fora do sorteio.", "Zaznaczone poziomy są ukryte i nie biorą udziału w losowaniu.", "勾选的关卡将隐藏，也不会被随机抽中。", "チェックしたステージは非表示になり、抽選対象から外れます。", "체크한 스테이지는 숨겨지며 무작위 선택에서 제외됩니다.", "勾選的關卡會隱藏，也不會被隨機抽中。" },
        // ChoosePack
        new[] { "Choose a pack", "Choisir une collection", "Scegli una raccolta", "Sammlung auswählen", "Elige una colección", "Выберите набор", "Escolha uma coleção", "Wybierz kolekcję", "选择关卡集", "コレクションを選択", "모음 선택", "選擇關卡集" },
        // RestoreAll
        new[] { "Show all", "Tout afficher", "Mostra tutti", "Alle anzeigen", "Mostrar todos", "Показать все", "Mostrar todas", "Pokaż wszystkie", "全部恢复", "すべて表示", "모두 표시", "全部恢復" },
        // ClearTeam
        new[] { "Clear all picks", "Effacer les suggestions", "Cancella proposte", "Alle Tipps löschen", "Borrar sugerencias", "Очистить предложения", "Limpar sugestões", "Wyczyść propozycje", "清空推荐", "提案をすべて削除", "추천 모두 지우기", "清空推薦" }
    };

    static int language;
    internal static int Language => language;
    internal static bool IsChinese => language == 8 || language == 11;

    static int Normalize(int value) => value >= 0 && value < LanguageCount ? value : 0;

    internal static bool Refresh()
    {
        int next;
        try { next = Normalize((int)Localization.GetLanguage()); }
        catch (Exception) { next = 0; }
        bool changed = next != language;
        language = next;
        return changed;
    }

    internal static string Get(Word key) => Get(language, key);

    internal static string Get(int lang, Word key)
    {
        int index = (int)key;
        if (index < 0 || index >= Rows.Length) return "";
        return Rows[index][Normalize(lang)];
    }

    internal static string Levels(int count, bool total)
    {
        if (language < 8)
        {
            if (count == 1) return Format(Word.OneLevel, count);
            if (language == 5 || language == 7)
            {
                int last = count % 10;
                bool teen = count % 100 >= 11 && count % 100 <= 14;
                if (language == 5 && last == 1 && !teen) return Format(Word.OneLevel, count);
                if (!teen && last >= 2 && last <= 4) return count + (language == 5 ? " уровня" : " poziomy");
            }
        }
        return Format(total ? Word.TotalLevels : Word.LevelCount, count);
    }

    internal static string Format(Word key, params object[] args) => Format(language, key, args);

    internal static string Format(int lang, Word key, params object[] args)
    {
        string template = Get(lang, key);
        try { return string.Format(CultureInfo.InvariantCulture, template, args); }
        catch (FormatException) { return string.Format(CultureInfo.InvariantCulture, Get(0, key), args); }
    }
}
