using System;
using System.Collections.Generic;
using System.Globalization;

namespace StockFishChess.Chess
{
    public enum GameLanguage { EnglishUS, EnglishUK, Italian, Spanish, German, Russian, French }

    public static class ChessLocalization
    {
        public static GameLanguage Language { get; private set; }
        public static string Locale => LocaleFor(Language);
        public static CultureInfo Culture => CultureInfo.GetCultureInfo(Locale);
        public static IEnumerable<string> Keys => Translations.Keys;

        static ChessLocalization()
        {
            foreach (TimePreset preset in TimePreset.Defaults())
                if (Translations.TryGetValue(preset.Name, out string[] text))
                    Translations[preset.Name.Replace('—', '-')] = text;
        }

        public static GameLanguage Detect(string language, string country = null)
        {
            string[] parts = (language ?? "").Trim().Replace('_', '-').Split('-');
            if (string.IsNullOrWhiteSpace(country))
                for (int i = 1; i < parts.Length; i++)
                    if (parts[i].Length == 2) { country = parts[i]; break; }
            switch (parts[0].ToLowerInvariant())
            {
                case "en": return string.Equals(country?.Trim(), "GB", StringComparison.OrdinalIgnoreCase) ? GameLanguage.EnglishUK : GameLanguage.EnglishUS;
                case "it": return GameLanguage.Italian;
                case "es": return GameLanguage.Spanish;
                case "de": return GameLanguage.German;
                case "ru": return GameLanguage.Russian;
                case "fr": return GameLanguage.French;
                default: return GameLanguage.EnglishUS;
            }
        }

        public static void SetLanguage(GameLanguage language)
        {
            Language = Enum.IsDefined(typeof(GameLanguage), language) ? language : GameLanguage.EnglishUS;
        }

        public static string LocaleFor(GameLanguage language)
        {
            switch (language)
            {
                case GameLanguage.EnglishUK: return "en-GB";
                case GameLanguage.Italian: return "it-IT";
                case GameLanguage.Spanish: return "es-ES";
                case GameLanguage.German: return "de-DE";
                case GameLanguage.Russian: return "ru-RU";
                case GameLanguage.French: return "fr-FR";
                default: return "en-US";
            }
        }

        public static string Text(string source)
        {
            if (string.IsNullOrEmpty(source)) return source;
            if (Language == GameLanguage.EnglishUK)
            {
                if (source == "Color") return "Colour";
                if (source == "Your color") return "Your colour";
            }
            int index = (int)Language - (int)GameLanguage.Italian;
            return index >= 0 && Translations.TryGetValue(source, out string[] values) ? values[index] : source;
        }

        public static string Format(string source, params object[] arguments) => string.Format(Culture, Text(source), arguments);

        private static readonly Dictionary<string, string[]> Translations = new Dictionary<string, string[]>(StringComparer.Ordinal)
        {
            { "Play", new[] { "Gioca", "Jugar", "Spielen", "Играть", "Jouer" } },
            { "Play chess   >", new[] { "Gioca a scacchi   >", "Jugar al ajedrez   >", "Schach spielen   >", "Играть в шахматы   >", "Jouer aux échecs   >" } },
            { "STOCKFISH   /   NEW MATCH", new[] { "STOCKFISH   /   NUOVA PARTITA", "STOCKFISH   /   NUEVA PARTIDA", "STOCKFISH   /   NEUE PARTIE", "STOCKFISH   /   НОВАЯ ПАРТИЯ", "STOCKFISH   /   NOUVELLE PARTIE" } },
            { "Make your next move.", new[] { "Fai la tua prossima mossa.", "Haz tu próxima jugada.", "Mach deinen nächsten Zug.", "Сделайте следующий ход.", "À vous de jouer." } },
            { "Difficulty", new[] { "Difficoltà", "Dificultad", "Schwierigkeit", "Сложность", "Difficulté" } },
            { "01   CHOOSE YOUR OPPONENT", new[] { "01   SCEGLI L’AVVERSARIO", "01   ELIGE TU RIVAL", "01   WÄHLE DEINEN GEGNER", "01   ВЫБЕРИТЕ СОПЕРНИКА", "01   CHOISISSEZ VOTRE ADVERSAIRE" } },
            { "Your pieces", new[] { "I tuoi pezzi", "Tus piezas", "Deine Figuren", "Ваши фигуры", "Vos pièces" } },
            { "02   YOUR PIECES", new[] { "02   I TUOI PEZZI", "02   TUS PIEZAS", "02   DEINE FIGUREN", "02   ВАШИ ФИГУРЫ", "02   VOS PIÈCES" } },
            { "Time", new[] { "Tempo", "Tiempo", "Bedenkzeit", "Время", "Temps" } },
            { "03   TIME TO THINK", new[] { "03   TEMPO DI RIFLESSIONE", "03   TIEMPO PARA PENSAR", "03   BEDENKZEIT", "03   ВРЕМЯ НА ОБДУМЫВАНИЕ", "03   TEMPS DE RÉFLEXION" } },
            { "Color", new[] { "Colore", "Color", "Farbe", "Цвет", "Couleur" } },
            { "Your color", new[] { "Il tuo colore", "Tu color", "Deine Farbe", "Ваш цвет", "Votre couleur" } },
            { "White", new[] { "Bianco", "Blancas", "Weiß", "Белые", "Blancs" } },
            { "Black", new[] { "Nero", "Negras", "Schwarz", "Чёрные", "Noirs" } },
            { "Random", new[] { "Casuale", "Aleatorio", "Zufällig", "Случайный", "Aléatoire" } },
            { "Beginner", new[] { "Principiante", "Principiante", "Anfänger", "Новичок", "Débutant" } },
            { "Easy", new[] { "Facile", "Fácil", "Leicht", "Легко", "Facile" } },
            { "Normal", new[] { "Normale", "Normal", "Normal", "Средне", "Normal" } },
            { "Hard", new[] { "Difficile", "Difícil", "Schwer", "Сложно", "Difficile" } },
            { "Expert", new[] { "Esperto", "Experto", "Experte", "Эксперт", "Expert" } },
            { "Master", new[] { "Maestro", "Maestro", "Meister", "Мастер", "Maître" } },
            { "Max", new[] { "Massimo", "Máximo", "Maximum", "Максимум", "Maximum" } },
            { "A relaxed opponent for learning the moves.", new[] { "Un avversario tranquillo per imparare le mosse.", "Un rival tranquilo para aprender los movimientos.", "Ein entspannter Gegner zum Erlernen der Züge.", "Несложный соперник для изучения ходов.", "Un adversaire accessible pour apprendre les déplacements." } },
            { "Gentle practice with Stockfish's lowest skill.", new[] { "Allenamento con il livello più basso di Stockfish.", "Práctica sencilla con el nivel más bajo de Stockfish.", "Entspanntes Üben auf Stockfishs niedrigster Spielstärke.", "Лёгкая тренировка на минимальном уровне Stockfish.", "Un entraînement en douceur au niveau le plus bas de Stockfish." } },
            { "Gentle practice with the lowest engine skill.", new[] { "Allenamento con il livello più basso del motore.", "Práctica sencilla con el nivel más bajo del motor.", "Entspanntes Üben auf der niedrigsten Engine-Spielstärke.", "Лёгкая тренировка на минимальном уровне движка.", "Un entraînement en douceur au niveau le plus bas du moteur." } },
            { "A balanced challenge for regular players.", new[] { "Una sfida equilibrata per chi gioca regolarmente.", "Un reto equilibrado para jugadores habituales.", "Eine ausgewogene Herausforderung für regelmäßige Spieler.", "Сбалансированная сложность для тех, кто играет регулярно.", "Un défi équilibré pour les joueurs réguliers." } },
            { "A stronger, more accurate opponent.", new[] { "Un avversario più forte e preciso.", "Un rival más fuerte y preciso.", "Ein stärkerer, präziserer Gegner.", "Более сильный и точный соперник.", "Un adversaire plus fort et plus précis." } },
            { "A demanding tactical challenge.", new[] { "Una sfida tattica impegnativa.", "Un reto táctico exigente.", "Eine anspruchsvolle taktische Herausforderung.", "Сложное тактическое испытание.", "Un défi tactique exigeant." } },
            { "Very strong play for experienced players.", new[] { "Gioco molto forte per giocatori esperti.", "Un nivel muy alto para jugadores experimentados.", "Sehr starkes Spiel für erfahrene Spieler.", "Очень сильная игра для опытных шахматистов.", "Un niveau très élevé pour les joueurs expérimentés." } },
            { "Stockfish at full strength, with no Elo limit.", new[] { "Stockfish alla massima forza, senza limite Elo.", "Stockfish a plena potencia, sin límite Elo.", "Stockfish mit voller Spielstärke, ohne Elo-Limit.", "Stockfish на полной силе, без ограничения Эло.", "Stockfish à pleine puissance, sans limite Elo." } },
            { "Unlimited", new[] { "Senza limite", "Sin límite", "Unbegrenzt", "Без ограничения", "Illimité" } },
            { "Custom", new[] { "Personalizzato", "Personalizado", "Benutzerdefiniert", "Своё время", "Personnalisé" } },
            { "Bullet — 1 minute", new[] { "Bullet — 1 minuto", "Bullet — 1 minuto", "Bullet — 1 Minute", "Пуля — 1 минута", "Bullet — 1 minute" } },
            { "Blitz — 3 minutes", new[] { "Blitz — 3 minuti", "Blitz — 3 minutos", "Blitz — 3 Minuten", "Блиц — 3 минуты", "Blitz — 3 minutes" } },
            { "Blitz — 5 minutes", new[] { "Blitz — 5 minuti", "Blitz — 5 minutos", "Blitz — 5 Minuten", "Блиц — 5 минут", "Blitz — 5 minutes" } },
            { "Rapid — 10 minutes", new[] { "Rapid — 10 minuti", "Rápidas — 10 minutos", "Schnellschach — 10 Minuten", "Рапид — 10 минут", "Rapide — 10 minutes" } },
            { "Rapid — 15 minutes", new[] { "Rapid — 15 minuti", "Rápidas — 15 minutos", "Schnellschach — 15 Minuten", "Рапид — 15 минут", "Rapide — 15 minutes" } },
            { "Classical — 30 minutes", new[] { "Classica — 30 minuti", "Clásicas — 30 minutos", "Klassisch — 30 Minuten", "Классика — 30 минут", "Classique — 30 minutes" } },
            { "Starting minutes per player", new[] { "Minuti iniziali per giocatore", "Minutos iniciales por jugador", "Startminuten pro Spieler", "Минут на игрока", "Minutes initiales par joueur" } },
            { "Extra seconds after each move", new[] { "Secondi aggiunti dopo ogni mossa", "Segundos añadidos tras cada jugada", "Zusatzsekunden nach jedem Zug", "Добавление секунд за ход", "Secondes ajoutées après chaque coup" } },
            { "Each player gets the same starting time. Extra seconds are added after a completed move.", new[] { "Ogni giocatore ha lo stesso tempo iniziale. I secondi aggiuntivi si sommano dopo ogni mossa completata.", "Cada jugador recibe el mismo tiempo inicial. Los segundos extra se añaden tras completar una jugada.", "Beide Spieler erhalten dieselbe Startzeit. Nach jedem abgeschlossenen Zug werden Zusatzsekunden gutgeschrieben.", "У обоих игроков одинаковое начальное время. Дополнительные секунды начисляются после завершённого хода.", "Chaque joueur dispose du même temps initial. Des secondes sont ajoutées après chaque coup terminé." } },
            { "Gameplay preferences  +", new[] { "Preferenze di gioco  +", "Preferencias de juego  +", "Spieleinstellungen  +", "Настройки игры  +", "Préférences de jeu  +" } },
            { "Advanced settings {0}", new[] { "Impostazioni avanzate {0}", "Ajustes avanzados {0}", "Erweiterte Einstellungen {0}", "Расширенные настройки {0}", "Paramètres avancés {0}" } },
            { "Show available moves", new[] { "Mostra le mosse disponibili", "Mostrar jugadas disponibles", "Mögliche Züge anzeigen", "Показывать доступные ходы", "Afficher les coups possibles" } },
            { "Highlight the last move", new[] { "Evidenzia l’ultima mossa", "Resaltar la última jugada", "Letzten Zug hervorheben", "Выделять последний ход", "Surligner le dernier coup" } },
            { "Highlight the selected piece", new[] { "Evidenzia il pezzo selezionato", "Resaltar la pieza seleccionada", "Ausgewählte Figur hervorheben", "Выделять выбранную фигуру", "Surligner la pièce sélectionnée" } },
            { "Highlight a king in check", new[] { "Evidenzia il re sotto scacco", "Resaltar al rey en jaque", "König im Schach hervorheben", "Выделять короля под шахом", "Surligner le roi en échec" } },
            { "Animate moves", new[] { "Anima le mosse", "Animar las jugadas", "Züge animieren", "Анимация ходов", "Animer les coups" } },
            { "Sound effects", new[] { "Effetti sonori", "Efectos de sonido", "Soundeffekte", "Звуковые эффекты", "Effets sonores" } },
            { "Allow undo (casual play)", new[] { "Consenti annullamento mosse", "Permitir deshacer jugadas", "Züge zurücknehmen erlauben", "Разрешить отмену ходов", "Autoriser l’annulation des coups" } },
            { "Always promote to a queen", new[] { "Promuovi sempre a donna", "Coronar siempre como dama", "Immer in eine Dame umwandeln", "Всегда превращать в ферзя", "Toujours promouvoir en dame" } },
            { "Offline play. No account or connection needed.", new[] { "Gioca offline. Non servono account né connessione.", "Juega sin conexión. No necesitas cuenta ni conexión.", "Offline spielen. Kein Konto und keine Verbindung nötig.", "Играйте офлайн. Аккаунт и подключение не нужны.", "Jouez hors ligne. Aucun compte ni connexion nécessaire." } },
            { "Undo", new[] { "Annulla", "Deshacer", "Zurücknehmen", "Отменить ход", "Annuler" } },
            { "Claim draw", new[] { "Richiedi patta", "Reclamar tablas", "Remis reklamieren", "Требовать ничью", "Réclamer la nulle" } },
            { "Cancel claim", new[] { "Annulla richiesta", "Cancelar reclamación", "Reklamation abbrechen", "Отменить требование", "Annuler la demande" } },
            { "Copy match", new[] { "Copia partita", "Copiar partida", "Partie kopieren", "Копировать партию", "Copier la partie" } },
            { "New game", new[] { "Nuova partita", "Nueva partida", "Neue Partie", "Новая партия", "Nouvelle partie" } },
            { "Settings", new[] { "Impostazioni", "Ajustes", "Einstellungen", "Настройки", "Paramètres" } },
            { "Resign", new[] { "Abbandona", "Abandonar", "Aufgeben", "Сдаться", "Abandonner" } },
            { "THE MATCH RECORD", new[] { "LE MOSSE DELLA PARTITA", "REGISTRO DE LA PARTIDA", "PARTIEVERLAUF", "ЗАПИСЬ ПАРТИИ", "HISTORIQUE DE LA PARTIE" } },
            { "Your moves will appear here.", new[] { "Le tue mosse appariranno qui.", "Tus jugadas aparecerán aquí.", "Deine Züge erscheinen hier.", "Здесь будут ваши ходы.", "Vos coups apparaîtront ici." } },
            { "{0} opponent", new[] { "Avversario: {0}", "Rival: {0}", "Gegner: {0}", "Соперник: {0}", "Adversaire : {0}" } },
            { "White took: {0}\nBlack took: {1}", new[] { "Il Bianco ha catturato: {0}\nIl Nero ha catturato: {1}", "Blancas capturaron: {0}\nNegras capturaron: {1}", "Weiß schlug: {0}\nSchwarz schlug: {1}", "Белые взяли: {0}\nЧёрные взяли: {1}", "Prises des Blancs : {0}\nPrises des Noirs : {1}" } },
            { "WHITE", new[] { "BIANCO", "BLANCAS", "WEISS", "БЕЛЫЕ", "BLANCS" } },
            { "BLACK", new[] { "NERO", "NEGRAS", "SCHWARZ", "ЧЁРНЫЕ", "NOIRS" } },
            { "WHITE / YOU", new[] { "BIANCO / TU", "BLANCAS / TÚ", "WEISS / DU", "БЕЛЫЕ / ВЫ", "BLANCS / VOUS" } },
            { "BLACK / YOU", new[] { "NERO / TU", "NEGRAS / TÚ", "SCHWARZ / DU", "ЧЁРНЫЕ / ВЫ", "NOIRS / VOUS" } },
            { "WHITE / Stockfish", new[] { "BIANCO / Stockfish", "BLANCAS / Stockfish", "WEISS / Stockfish", "БЕЛЫЕ / Stockfish", "BLANCS / Stockfish" } },
            { "BLACK / Stockfish", new[] { "NERO / Stockfish", "NEGRAS / Stockfish", "SCHWARZ / Stockfish", "ЧЁРНЫЕ / Stockfish", "NOIRS / Stockfish" } },
            { "That move does not allow a draw claim. Choose another, or cancel the claim.", new[] { "Questa mossa non consente di richiedere la patta. Scegline un’altra o annulla la richiesta.", "Esa jugada no permite reclamar tablas. Elige otra o cancela la reclamación.", "Mit diesem Zug kannst du kein Remis reklamieren. Wähle einen anderen oder brich die Reklamation ab.", "Этот ход не позволяет требовать ничью. Выберите другой или отмените требование.", "Ce coup ne permet pas de réclamer la nulle. Choisissez-en un autre ou annulez la demande." } },
            { "Choose your intended move to claim a draw. Tap Cancel claim to continue playing.", new[] { "Scegli la mossa prevista per richiedere la patta. Tocca Annulla richiesta per continuare a giocare.", "Elige la jugada prevista para reclamar tablas. Toca Cancelar reclamación para seguir jugando.", "Wähle deinen geplanten Zug, um Remis zu reklamieren. Tippe auf Reklamation abbrechen, um weiterzuspielen.", "Выберите намеченный ход для требования ничьей. Нажмите «Отменить требование», чтобы продолжить игру.", "Choisissez le coup prévu pour réclamer la nulle. Touchez Annuler la demande pour continuer à jouer." } },
            { "Preparing your game…", new[] { "Preparazione della partita…", "Preparando la partida…", "Deine Partie wird vorbereitet…", "Подготовка партии…", "Préparation de votre partie…" } },
            { "Opponent is thinking…", new[] { "L’avversario sta pensando…", "El rival está pensando…", "Der Gegner denkt nach…", "Соперник думает…", "L’adversaire réfléchit…" } },
            { "Your turn", new[] { "Tocca a te", "Tu turno", "Du bist am Zug", "Ваш ход", "À vous de jouer" } },
            { "Choose a piece for promotion. Your clock is running.", new[] { "Scegli il pezzo per la promozione. Il tuo tempo continua a scorrere.", "Elige una pieza para la promoción. Tu reloj sigue corriendo.", "Wähle eine Figur für die Umwandlung. Deine Uhr läuft weiter.", "Выберите фигуру для превращения. Ваше время идёт.", "Choisissez une pièce pour la promotion. Votre pendule tourne." } },
            { "Game paused", new[] { "Partita in pausa", "Partida en pausa", "Partie pausiert", "Игра приостановлена", "Partie en pause" } },
            { "Opponent unavailable. Retry or change settings.", new[] { "Avversario non disponibile. Riprova o cambia le impostazioni.", "Rival no disponible. Reintenta o cambia los ajustes.", "Gegner nicht verfügbar. Versuche es erneut oder ändere die Einstellungen.", "Соперник недоступен. Повторите попытку или измените настройки.", "Adversaire indisponible. Réessayez ou modifiez les paramètres." } },
            { "Check!", new[] { "Scacco!", "¡Jaque!", "Schach!", "Шах!", "Échec !" } },
            { "Restart this game?", new[] { "Ricominciare la partita?", "¿Reiniciar esta partida?", "Diese Partie neu starten?", "Начать эту партию заново?", "Recommencer cette partie ?" } },
            { "The current board and clocks will be reset.", new[] { "La scacchiera e gli orologi verranno azzerati.", "Se reiniciarán el tablero y los relojes.", "Brett und Uhren werden zurückgesetzt.", "Позиция и часы будут сброшены.", "L’échiquier et les pendules seront réinitialisés." } },
            { "Change game settings?", new[] { "Cambiare le impostazioni di gioco?", "¿Cambiar los ajustes de juego?", "Spieleinstellungen ändern?", "Изменить настройки игры?", "Modifier les paramètres de jeu ?" } },
            { "Your current match will be left behind.", new[] { "La partita in corso verrà abbandonata.", "Se abandonará la partida actual.", "Deine aktuelle Partie wird verlassen.", "Текущая партия будет оставлена.", "Votre partie en cours sera quittée." } },
            { "Resign this game?", new[] { "Abbandonare la partita?", "¿Abandonar esta partida?", "Diese Partie aufgeben?", "Сдаться в этой партии?", "Abandonner cette partie ?" } },
            { "This will end the current match.", new[] { "La partita in corso terminerà.", "Esto terminará la partida actual.", "Damit endet die aktuelle Partie.", "Текущая партия завершится.", "Cela mettra fin à la partie en cours." } },
            { "Both clocks are paused while you decide.", new[] { "Entrambi gli orologi sono in pausa mentre decidi.", "Ambos relojes están en pausa mientras decides.", "Beide Uhren sind pausiert, während du entscheidest.", "Оба таймера остановлены, пока вы принимаете решение.", "Les deux pendules sont en pause pendant votre choix." } },
            { "Continue", new[] { "Continua", "Continuar", "Fortfahren", "Продолжить", "Continuer" } },
            { "Keep playing", new[] { "Continua a giocare", "Seguir jugando", "Weiterspielen", "Продолжить игру", "Continuer à jouer" } },
            { "Promote your pawn", new[] { "Promuovi il pedone", "Corona tu peón", "Bauern umwandeln", "Превращение пешки", "Promouvoir votre pion" } },
            { "Choose its new piece. The move is completed after your choice.", new[] { "Scegli il nuovo pezzo. La mossa si completa dopo la scelta.", "Elige la nueva pieza. La jugada se completa tras tu elección.", "Wähle die neue Figur. Der Zug wird nach deiner Wahl abgeschlossen.", "Выберите новую фигуру. Ход завершится после выбора.", "Choisissez la nouvelle pièce. Le coup sera terminé après votre choix." } },
            { "Queen", new[] { "Donna", "Dama", "Dame", "Ферзь", "Dame" } },
            { "Rook", new[] { "Torre", "Torre", "Turm", "Ладья", "Tour" } },
            { "Bishop", new[] { "Alfiere", "Alfil", "Läufer", "Слон", "Fou" } },
            { "Knight", new[] { "Cavallo", "Caballo", "Springer", "Конь", "Cavalier" } },
            { "Choose a different move", new[] { "Scegli un’altra mossa", "Elegir otra jugada", "Anderen Zug wählen", "Выбрать другой ход", "Choisir un autre coup" } },
            { "Play again", new[] { "Gioca ancora", "Volver a jugar", "Erneut spielen", "Играть снова", "Rejouer" } },
            { "Change settings", new[] { "Cambia impostazioni", "Cambiar ajustes", "Einstellungen ändern", "Изменить настройки", "Modifier les paramètres" } },
            { "View final board", new[] { "Mostra la posizione finale", "Ver tablero final", "Endstellung ansehen", "Посмотреть итоговую позицию", "Voir la position finale" } },
            { "The final board and move history are yours to review.", new[] { "Puoi rivedere la posizione finale e la cronologia delle mosse.", "Puedes revisar el tablero final y el historial de jugadas.", "Du kannst die Endstellung und den Partieverlauf ansehen.", "Вы можете просмотреть итоговую позицию и историю ходов.", "Vous pouvez consulter la position finale et l’historique des coups." } },
            { "Let's get you playing again", new[] { "Torniamo a giocare", "Volvamos a jugar", "Spielen wir weiter", "Вернёмся к игре", "Reprenons la partie" } },
            { "Your position is safe and both clocks are paused.", new[] { "La tua posizione è al sicuro ed entrambi gli orologi sono in pausa.", "Tu posición está a salvo y ambos relojes están en pausa.", "Deine Stellung ist gesichert und beide Uhren sind pausiert.", "Ваша позиция сохранена, оба таймера остановлены.", "Votre position est préservée et les deux pendules sont en pause." } },
            { "The chess engine could not be loaded on this device. Check that the correct game build is installed.", new[] { "Impossibile caricare il motore scacchistico su questo dispositivo. Verifica di aver installato la versione corretta del gioco.", "No se pudo cargar el motor de ajedrez en este dispositivo. Comprueba que instalaste la versión correcta del juego.", "Die Schach-Engine konnte auf diesem Gerät nicht geladen werden. Prüfe, ob die richtige Spielversion installiert ist.", "Не удалось загрузить шахматный движок на этом устройстве. Проверьте, что установлена подходящая версия игры.", "Le moteur d’échecs n’a pas pu être chargé sur cet appareil. Vérifiez que la bonne version du jeu est installée." } },
            { "The opponent took too long to respond. Your position is safe and both clocks are paused.", new[] { "L’avversario ha impiegato troppo tempo a rispondere. La posizione è al sicuro ed entrambi gli orologi sono in pausa.", "El rival tardó demasiado en responder. Tu posición está a salvo y ambos relojes están en pausa.", "Der Gegner hat zu lange gebraucht. Deine Stellung ist gesichert und beide Uhren sind pausiert.", "Соперник слишком долго не отвечал. Ваша позиция сохранена, оба таймера остановлены.", "L’adversaire a mis trop de temps à répondre. Votre position est préservée et les deux pendules sont en pause." } },
            { "This game supports Windows and Android. The chess engine is unavailable on this platform.", new[] { "Il gioco supporta Windows e Android. Il motore scacchistico non è disponibile su questa piattaforma.", "Este juego es compatible con Windows y Android. El motor de ajedrez no está disponible en esta plataforma.", "Dieses Spiel unterstützt Windows und Android. Die Schach-Engine ist auf dieser Plattform nicht verfügbar.", "Игра поддерживает Windows и Android. На этой платформе шахматный движок недоступен.", "Ce jeu prend en charge Windows et Android. Le moteur d’échecs n’est pas disponible sur cette plateforme." } },
            { "The opponent could not continue. Your position is safe and both clocks are paused. You can retry or start another match.", new[] { "L’avversario non può continuare. La posizione è al sicuro ed entrambi gli orologi sono in pausa. Puoi riprovare o iniziare un’altra partita.", "El rival no pudo continuar. Tu posición está a salvo y ambos relojes están en pausa. Puedes reintentar o iniciar otra partida.", "Der Gegner konnte nicht fortfahren. Deine Stellung ist gesichert und beide Uhren sind pausiert. Versuche es erneut oder starte eine neue Partie.", "Соперник не смог продолжить. Ваша позиция сохранена, оба таймера остановлены. Повторите попытку или начните новую партию.", "L’adversaire n’a pas pu continuer. Votre position est préservée et les deux pendules sont en pause. Réessayez ou commencez une autre partie." } },
            { "Retry", new[] { "Riprova", "Reintentar", "Erneut versuchen", "Повторить", "Réessayer" } },
            { "Restart game", new[] { "Ricomincia partita", "Reiniciar partida", "Partie neu starten", "Начать заново", "Recommencer la partie" } },
            { "Match copied and saved on this device.", new[] { "Partita copiata e salvata su questo dispositivo.", "Partida copiada y guardada en este dispositivo.", "Partie kopiert und auf diesem Gerät gespeichert.", "Партия скопирована и сохранена на этом устройстве.", "Partie copiée et enregistrée sur cet appareil." } },
            { "The match could not be saved. Please try again.", new[] { "Impossibile salvare la partita. Riprova.", "No se pudo guardar la partida. Inténtalo de nuevo.", "Die Partie konnte nicht gespeichert werden. Versuche es erneut.", "Не удалось сохранить партию. Повторите попытку.", "La partie n’a pas pu être enregistrée. Veuillez réessayer." } },
            { "Player", new[] { "Giocatore", "Jugador", "Spieler", "Игрок", "Joueur" } },
            { "You won by checkmate!", new[] { "Hai vinto per scacco matto!", "¡Ganaste por jaque mate!", "Du hast durch Schachmatt gewonnen!", "Вы выиграли, поставив мат!", "Vous avez gagné par échec et mat !" } },
            { "You lost by checkmate.", new[] { "Hai perso per scacco matto.", "Perdiste por jaque mate.", "Du hast durch Schachmatt verloren.", "Вы проиграли: вам поставили мат.", "Vous avez perdu par échec et mat." } },
            { "Draw by stalemate.", new[] { "Patta per stallo.", "Tablas por ahogado.", "Remis durch Patt.", "Ничья: пат.", "Nulle par pat." } },
            { "Draw — neither side can checkmate.", new[] { "Patta: nessuno può dare scacco matto.", "Tablas: ningún bando puede dar jaque mate.", "Remis — keine Seite kann mattsetzen.", "Ничья: ни одна сторона не может поставить мат.", "Nulle : aucun camp ne peut faire mat." } },
            { "Draw by repetition.", new[] { "Patta per ripetizione.", "Tablas por repetición.", "Remis durch Stellungswiederholung.", "Ничья: повторение позиции.", "Nulle par répétition." } },
            { "Draw by the move-count rule.", new[] { "Patta per la regola del conteggio delle mosse.", "Tablas por la regla del número de jugadas.", "Remis nach der Züge-Regel.", "Ничья по правилу количества ходов.", "Nulle selon la règle du nombre de coups." } },
            { "Draw by agreement.", new[] { "Patta d’accordo.", "Tablas por acuerdo.", "Remis durch Einigung.", "Ничья по соглашению.", "Nulle par accord mutuel." } },
            { "You won by resignation.", new[] { "Hai vinto per abbandono.", "Ganaste por abandono.", "Du hast durch Aufgabe gewonnen.", "Вы выиграли: соперник сдался.", "Vous avez gagné par abandon." } },
            { "You resigned. Your opponent won.", new[] { "Hai abbandonato. L’avversario ha vinto.", "Abandonaste. Tu rival ganó.", "Du hast aufgegeben. Dein Gegner hat gewonnen.", "Вы сдались. Соперник выиграл.", "Vous avez abandonné. Votre adversaire a gagné." } },
            { "Draw after resignation — no possible checkmate.", new[] { "Patta dopo l’abbandono: lo scacco matto non è possibile.", "Tablas tras el abandono: no es posible dar jaque mate.", "Remis nach Aufgabe — kein Schachmatt möglich.", "Ничья после сдачи: мат невозможен.", "Nulle après abandon : aucun mat n’est possible." } },
            { "Your opponent ran out of time. You won!", new[] { "L’avversario ha esaurito il tempo. Hai vinto!", "Tu rival se quedó sin tiempo. ¡Ganaste!", "Dein Gegner hat die Zeit überschritten. Du hast gewonnen!", "У соперника закончилось время. Вы выиграли!", "Votre adversaire a épuisé son temps. Vous avez gagné !" } },
            { "You ran out of time.", new[] { "Hai esaurito il tempo.", "Te quedaste sin tiempo.", "Deine Zeit ist abgelaufen.", "У вас закончилось время.", "Votre temps est écoulé." } },
            { "Draw on time — no possible checkmate.", new[] { "Patta per tempo esaurito: lo scacco matto non è possibile.", "Tablas por tiempo: no es posible dar jaque mate.", "Remis bei Zeitüberschreitung — kein Schachmatt möglich.", "Ничья по времени: мат невозможен.", "Nulle au temps : aucun mat n’est possible." } },
            { "Game over", new[] { "Partita terminata", "Fin de la partida", "Partie beendet", "Партия окончена", "Partie terminée" } }
        };
    }
}
