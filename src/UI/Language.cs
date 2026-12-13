internal static class Words
{
    // Column order follows SupportedLanguages in Assembly-CSharp.
    static readonly string[][] Rows = {
        "Official levels|Niveaux officiels|Livelli ufficiali|Offizielle Level|Niveles oficiales|Официальные уровни|Fases oficiais|Oficjalne poziomy|官方关卡|公式ステージ|공식 스테이지|官方關卡".Split('|'),
        "Favorites|Favoris|Preferiti|Favoriten|Favoritos|Избранное|Favoritos|Ulubione|收藏|お気に入り|즐겨찾기|收藏".Split('|'),
        "Locked|Verrouillé|Bloccato|Gesperrt|Bloqueado|Закрыто|Bloqueado|Zablokowane|锁定|未解放|잠김|鎖定".Split('|'),
        "Score|Score|Punti|Punkte|Puntos|Очки|Pontos|Punkty|分数|得点|점수|分數".Split('|'),
        "Save|Sauve.|Slot|Slot|Part.|Слот|Slot|Zapis|存档|セーブ|저장|存檔".Split('|'),
        "Shared local saves|Sauvegardes locales partagées|Salvataggi locali condivisi|Lokale Spielstände geteilt|Partidas locales comunes|Общие сохранения|Saves locais compartilhados|Wspólne zapisy lokalne|同机玩家共用存档|ローカルセーブ共有|로컬 저장 공유|同機玩家共用存檔".Split('|'),
        "Not owned|Non acquis|Non posseduto|Nicht gekauft|Sin comprar|Не куплено|Não adquirido|Nie zakupiono|未拥有|未購入|미보유|未擁有".Split('|'),
        "Select|Choisir|Seleziona|Auswählen|Elegir|Выбрать|Selecionar|Wybierz|确认|決定|선택|確認".Split('|'),
        "Back|Retour|Indietro|Zurück|Volver|Назад|Voltar|Wróć|返回|戻る|뒤로|返回".Split('|'),
        "Pin / unpin|Épingler|Fissa|Anheften|Fijar|Закрепить|Fixar|Przypnij|置顶 / 取消|ピン留め|고정|置頂 / 取消".Split('|'),
        "Normal|Normal|Normale|Normal|Normal|Обычный|Normal|Normalny|正常|通常|일반|正常".Split('|'),
        "Practice|Entraînement|Pratica|Übung|Práctica|Практика|Treino|Trening|练习|練習|연습|練習".Split('|'),
        "Survival|Survie|Sopravvivenza|Überleben|Supervivencia|Выживание|Sobrevivência|Przetrwanie|生存|サバイバル|생존|生存".Split('|'),
        "Current|Actuel|Attuale|Aktuell|Actual|Сейчас|Atual|Bieżący|当前|現在|현재|目前".Split('|'),
        "Combo|Combo|Combo|Kombo|Combo|Комбо|Combo|Kombinacja|连击|コンボ|콤보|連擊".Split('|'),
        "Orders|Commandes|Ordini|Bestellungen|Pedidos|Заказы|Pedidos|Zamówienia|订单|注文|주문|訂單".Split('|'),
        "Preview|Aperçu|Anteprima|Vorschau|Vista previa|Просмотр|Prévia|Podgląd|预览|プレビュー|미리보기|預覽".Split('|')
    };
    static int language;
    internal static void Refresh() { language = (int)Localization.GetLanguage(); }
    internal static string Get(int id) => Rows[id][language >= 0 && language < 12 ? language : 0];
}
