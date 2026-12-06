// All texts shown in the app, in four languages. Order of each entry: tr, en, de, ru.
using System;
using System.Collections.Generic;
using System.Globalization;

namespace NightShift
{
    static class T
    {
        public static readonly string[] Codes = { "tr", "en", "de", "ru" };
        public static readonly string[] Names = { "Türkçe", "English", "Deutsch", "Русский" };
        static readonly string[] Cultures = { "tr-TR", "en-US", "de-DE", "ru-RU" };

        public static string Language = "en";

        static readonly Dictionary<string, string[]> Texts = new Dictionary<string, string[]>
        {
            { "queue", new[] { "Sıradakiler", "Up next", "Warteschlange", "Очередь" } },
            { "total", new[] { "Toplam {0} GB", "Total {0} GB", "Gesamt {0} GB", "Всего {0} ГБ" } },
            { "when", new[] { "İndirme bitince", "When downloads finish", "Wenn Downloads fertig sind", "Когда загрузки завершатся" } },
            { "shutdown", new[] { "Bilgisayarı kapat", "Shut down", "Herunterfahren", "Выключить" } },
            { "sleep", new[] { "Uykuya al", "Sleep", "Energie sparen", "Спящий режим" } },
            { "delay", new[] { "Geri sayım süresi", "Countdown", "Countdown-Dauer", "Обратный отсчёт" } },
            { "minutes", new[] { "{0} dk", "{0} min", "{0} Min.", "{0} мин" } },
            { "start", new[] { "Başlat", "Start", "Starten", "Старт" } },
            { "stop", new[] { "Durdur", "Stop", "Stoppen", "Стоп" } },
            { "nothing", new[] { "Bekleyen indirme yok", "No pending downloads", "Keine ausstehenden Downloads", "Нет ожидающих загрузок" } },
            { "startDownload", new[] { "Lütfen bir indirme başlatın", "Please start a download", "Bitte starten Sie einen Download", "Пожалуйста, начните загрузку" } },
            { "waiting", new[] { "Sırada bekliyor", "Waiting in queue", "Wartet in der Warteschlange", "Ожидает в очереди" } },
            { "paused", new[] { "İndirme duraklatıldı", "Download paused", "Download pausiert", "Загрузка приостановлена" } },
            { "verifying", new[] { "Dosyalar doğrulanıyor", "Verifying files", "Dateien werden überprüft", "Проверка файлов" } },
            { "installing", new[] { "Dosyalar kuruluyor", "Installing files", "Dateien werden installiert", "Установка файлов" } },
            { "queueEmpty", new[] { "Sırada indirme yok", "No downloads in queue", "Keine Downloads in der Warteschlange", "В очереди нет загрузок" } },
            { "queued", new[] { "Sırada", "Queued", "In der Warteschlange", "В очереди" } },
            { "left", new[] { "{0} GB kaldı", "{0} GB left", "{0} GB übrig", "Осталось {0} ГБ" } },
            { "gb", new[] { "{0} GB", "{0} GB", "{0} GB", "{0} ГБ" } },
            { "pct", new[] { "%{0}", "{0}%", "{0} %", "{0} %" } },
            { "retry", new[] { "Tekrar deneniyor, lütfen bekleyin.", "Retrying, please wait.", "Neuer Versuch, bitte warten.", "Повторная попытка, подождите." } },
            { "unreachable", new[] { "İndirme bilgisine ulaşılamadı.", "Could not read download info.", "Download-Informationen nicht lesbar.", "Не удалось получить данные о загрузках." } },
            { "startFirst", new[] { "Lütfen önce bir indirme başlatın.", "Please start a download first.", "Bitte starten Sie zuerst einen Download.", "Сначала начните загрузку." } },
            { "cancelled", new[] { "İndirme iptal edildi.", "Download cancelled.", "Download abgebrochen.", "Загрузка отменена." } },
            { "checking", new[] { "Kontrol ediliyor...", "Checking...", "Wird geprüft...", "Проверка..." } },
            { "shutdownIn", new[] { "Kapanmaya {0} kaldı", "Shutting down in {0}", "Herunterfahren in {0}", "Выключение через {0}" } },
            { "sleepIn", new[] { "Uykuya {0} kaldı", "Going to sleep in {0}", "Energie sparen in {0}", "Переход в сон через {0}" } },
            { "finished", new[] { "İndirme tamamlandı.", "Downloads finished.", "Downloads abgeschlossen.", "Загрузки завершены." } },
            { "warnShutdown", new[] { "Bilgisayarınız kapanacak", "Your PC will shut down", "Ihr PC wird heruntergefahren", "Компьютер будет выключен" } },
            { "warnSleep", new[] { "Bilgisayarınız uyku moduna geçecek", "Your PC will go to sleep", "Ihr PC wechselt in den Energiesparmodus", "Компьютер перейдёт в спящий режим" } },
            { "warnInfo", new[] { "İndirmeleriniz tamamlandı", "Your downloads are complete", "Ihre Downloads sind abgeschlossen", "Ваши загрузки завершены" } },
            { "nowShutdown", new[] { "Şimdi kapat", "Shut down now", "Jetzt herunterfahren", "Выключить сейчас" } },
            { "nowSleep", new[] { "Şimdi uykuya al", "Sleep now", "Jetzt Energie sparen", "Перейти в сон сейчас" } },
            { "close", new[] { "Kapat", "Close", "Schließen", "Закрыть" } },
            { "minimize", new[] { "Simge durumuna küçült", "Minimize", "Minimieren", "Свернуть" } },
            { "woke", new[] { "Bilgisayar uyandı, geri sayım yeniden başlıyor.", "The PC woke up, the countdown is starting over.", "Der PC ist aufgewacht, der Countdown beginnt neu.", "Компьютер проснулся, отсчёт начнётся заново." } },
            { "steamClosed", new[] { "Steam kapalı, indirme duruyor.", "Steam is closed, the download is stopped.", "Steam ist geschlossen, der Download steht.", "Steam закрыт, загрузка остановлена." } },
            { "epicClosed", new[] { "Epic Games kapalı, indirme duruyor.", "Epic Games is closed, the download is stopped.", "Epic Games ist geschlossen, der Download steht.", "Epic Games закрыт, загрузка остановлена." } },
            { "confirmExit", new[] { "İndirmeler hâlâ izleniyor. Çıkarsanız indirme bitince bilgisayara hiçbir şey yapılmaz. Yine de çıkılsın mı?", "Downloads are still being watched. If you quit, nothing will happen to the PC when they finish. Quit anyway?", "Die Downloads werden noch überwacht. Wenn Sie beenden, passiert nach dem Ende nichts mit dem PC. Trotzdem beenden?", "Загрузки ещё отслеживаются. Если выйти, по их завершении с компьютером ничего не произойдёт. Всё равно выйти?" } },
            { "powerFailed", new[] { "Kapatma komutu çalışmadı. Lütfen bilgisayarı elle kapatın.", "The shutdown command failed. Please shut the PC down yourself.", "Der Befehl ist fehlgeschlagen. Bitte fahren Sie den PC selbst herunter.", "Команда не сработала. Пожалуйста, выключите компьютер вручную." } },
            { "latest", new[] { "En geç saat", "Latest time", "Spätestens", "Не позже" } },
            { "warnDeadline", new[] { "Belirlediğiniz saat geldi", "The time you set has come", "Die eingestellte Uhrzeit ist erreicht", "Наступило заданное время" } },
            { "deadlineReached", new[] { "Belirlenen saat geldi.", "The set time has come.", "Eingestellte Uhrzeit erreicht.", "Заданное время наступило." } },
            { "history", new[] { "Geçmiş", "History", "Verlauf", "История" } },
            { "back", new[] { "Geri", "Back", "Zurück", "Назад" } },
            { "historyEmpty", new[] { "Henüz kayıt yok", "No entries yet", "Noch keine Einträge", "Записей пока нет" } },
            { "log_shutdown", new[] { "Bilgisayar kapatıldı", "PC shut down", "PC heruntergefahren", "Компьютер выключен" } },
            { "log_sleep", new[] { "Uykuya alındı", "PC put to sleep", "Energiesparmodus", "Переход в сон" } },
            { "log_error", new[] { "Hata", "Error", "Fehler", "Ошибка" } },
            { "why_downloads", new[] { "İndirmeler tamamlandı", "Downloads finished", "Downloads abgeschlossen", "Загрузки завершены" } },
            { "why_deadline", new[] { "En geç saat geldi", "Latest time reached", "Späteste Uhrzeit erreicht", "Наступило крайнее время" } },
            { "why_power", new[] { "Kapatma veya uyku komutu çalışmadı", "The shutdown or sleep command failed", "Befehl zum Herunterfahren fehlgeschlagen", "Команда выключения или сна не сработала" } },
            { "why_read", new[] { "İndirme bilgisi okunamadı", "Download info could not be read", "Download-Informationen nicht lesbar", "Не удалось получить данные о загрузках" } },
            { "language",new[] { "Dil", "Language", "Sprache", "Язык" } }
        };

        static int Index
        {
            get
            {
                int i = Array.IndexOf(Codes, Language);
                return i < 0 ? 1 : i;
            }
        }

        public static CultureInfo Culture
        {
            get { return CultureInfo.GetCultureInfo(Cultures[Index]); }
        }

        public static string Get(string key)
        {
            return Texts[key][Index];
        }

        // For keys read from the history file: an unknown one is shown as it is.
        public static string Find(string key)
        {
            return Texts.ContainsKey(key) ? Get(key) : key;
        }

        public static string F(string key, params object[] args)
        {
            return string.Format(Culture, Get(key), args);
        }

        // The language to start with: the system language if supported, otherwise English.
        public static string Default()
        {
            string system = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName.ToLowerInvariant();
            return Array.IndexOf(Codes, system) >= 0 ? system : "en";
        }
    }
}
