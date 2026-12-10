/* Lessons 23-26 (unit 7: Cisco equipment and IOS). Facts and page numbers from
   E:\quiz-games\curriculum\lessons\23..26 ("שער לרשת" 2.3, pp. 73-87). Each lesson: cards (text / check), quiz, mini-game. */
window.TG_LESSONS = [
{
  id: 0, n: 23, title: 'ציוד סיסקו וחיבור אליו', opens: 'מזמרה (Garden shears)',
  cards: [
    { t: 'text', title: 'הדוכן הוא מתג', lines: [
      'הדוכן על הגבעה הוא לא סתם דוכן: זה מתג תעשייתי של סיסקו.',
      'בבית יש קופסה אחת שמגדירים באתר. בארגון יש ציוד מנוהל עם מערכת הפעלה, הרבה הגדרות ותעבורה גדולה.',
      'מערכת ההפעלה של נתבים ומתגים של סיסקו נקראת Cisco IOS (לא ה-iOS של אפל).'] },
    { t: 'text', title: 'ארבעה זיכרונות', lines: ['לכל נתב ומתג ארבעה זיכרונות, ולכל אחד תפקיד:'],
      code: 'ROM    POST + Boot Loader (האתחול)\nFlash  IOS, מערכת ההפעלה (קובץ bin)\nNVRAM  startup-config (נשמר בלי חשמל)\nRAM    running-config (נמחק בכיבוי)' },
    { t: 'check', q: 'באיזה זיכרון שמורה מערכת ההפעלה IOS?', o: ['RAM', 'Flash', 'NVRAM', 'ROM'], c: 1,
      e: 'IOS שמורה ב-Flash, ובהדלקה מועתקת ל-RAM.' },
    { t: 'text', title: 'running מול startup', lines: [
      'כל שינוי הגדרה נכנס מיד ל-running-config, שנמצא ב-RAM.',
      'בכיבוי, RAM נמחק. רק מה ששמרנו ל-startup-config (ב-NVRAM) נשאר.',
      'פקודת השמירה (במצב #):'], code: 'Switch#copy running-config startup-config\nSwitch#write          ← הקיצור' },
    { t: 'check', q: 'שיניתם הגדרה בנתב ולא שמרתם. מה יקרה אחרי ניתוק חשמל?', o: ['השינוי יישמר', 'השינוי יימחק', 'הנתב לא יעלה', 'ה-IOS יימחק'], c: 1,
      e: 'השינוי היה רק ב-running-config שב-RAM, ו-RAM נמחק כשאין חשמל.' },
    { t: 'text', title: 'תהליך האתחול', lines: ['כשמדליקים נתב או מתג, זה הסדר:'],
      code: '1. POST       בדיקת מעבד, RAM ו-Flash (מ-ROM)\n2. Boot Loader (מ-ROM)\n3. IOS        נטען מ-Flash ל-RAM\n4. startup-config נטען, ומעכשיו הוא running-config' },
    { t: 'text', title: 'איך מתחברים?', lines: [
      'קונסול: כבל תכלת ישיר מהמחשב. ככה מגדירים מתג חדש, שעוד אין לו כתובת IP.',
      'Telnet: מרחוק דרך הרשת, אבל הכול עובר גלוי, גם הסיסמה.',
      'SSH: כמו Telnet, אבל מוצפן. תמיד עדיף SSH.',
      'AUX: דרך מודם וקו טלפון. כמעט לא בשימוש היום.'] },
    { t: 'check', q: 'במה מתחברים להגדרה ראשונית של מתג חדש?', o: ['Telnet', 'SSH', 'כבל קונסול', 'דפדפן'], c: 2,
      e: 'למתג חדש אין עדיין כתובת IP, אז Telnet ו-SSH לא יעבדו. מתחברים בכבל קונסול.' },
    { t: 'text', title: 'הנוריות מספרות', lines: [
      'ירוק: החיבור תקין ופעיל. מהבהב: עוברת תנועה.',
      'כתום: יש חיבור, אבל עוד לא פעיל. כבוי: הממשק כבוי.'] },
  ],
  quiz: [
    { q: 'איפה שמור קובץ startup-config?', o: ['RAM', 'NVRAM', 'Flash', 'ROM'], c: 1, e: 'ב-NVRAM, זיכרון שלא נמחק כשאין חשמל.' },
    { q: 'running-config נשמר גם אחרי ניתוק חשמל.', o: ['נכון', 'לא נכון'], c: 1, e: 'לא נכון: running-config נמצא ב-RAM, שנמחק בכיבוי.' },
    { q: 'מה בודק ה-POST?', o: ['את המעבד, ה-RAM וה-Flash', 'את טבלת הניתוב', 'את הסיסמאות', 'את הכבלים'], c: 0, e: 'Power On Self-Test: בדיקה עצמית של החומרה, מתוך ROM.' },
    { q: 'למה עדיף SSH על Telnet?', o: ['SSH מהיר יותר', 'SSH מצפין את המידע', 'SSH לא צריך רשת', 'SSH לא צריך סיסמה'], c: 1, e: 'ב-Telnet הכול גלוי. SSH מצפין.' },
    { q: 'נורית הפורט במתג כתומה. מה זה אומר?', o: ['תקין ופעיל', 'יש חיבור, אבל עוד לא פעיל', 'הרבה תנועה', 'הפורט כבוי'], c: 1, e: 'כתום: יש חיבור אך לא פעיל. ירוק: תקין.' },
    { q: 'מה הסדר הנכון באתחול?', o: ['IOS, POST, Boot Loader', 'POST, Boot Loader, IOS, startup-config', 'startup-config, IOS, POST', 'Boot Loader, startup-config, POST'], c: 1,
      e: 'בדיקה עצמית, תוכנת אתחול, מערכת ההפעלה, ובסוף ההגדרות.' },
  ],
  game: 'memory'
},
{
  id: 1, n: 24, title: 'מערכת ההפעלה IOS: המצבים', opens: 'חרמש (Scythe)',
  cards: [
    { t: 'text', title: 'IOS מדבר בפקודות', lines: [
      'ב-IOS אין עכבר: כותבים פקודות בממשק שנקרא CLI.',
      'הסימן בסוף השורה (prompt) אומר באיזה מצב אנחנו, ומה מותר לעשות.'] },
    { t: 'text', title: 'ארבעה מצבים', lines: ['כל מצב והסימן שלו:'],
      code: 'Switch>              User EXEC: מעט פקודות, רק לצפייה\nSwitch#              Privileged EXEC: מנהל, כל הפקודות\nSwitch(config)#      Global Config: הגדרות כלליות\nSwitch(config-if)#   Interface: הגדרות של ממשק אחד' },
    { t: 'check', q: 'מה אומר הסימן # בסוף השורה (Switch#)?', o: ['מצב משתמש', 'מצב מנהל: Privileged EXEC', 'מצב הגדרות', 'המתג כבוי'], c: 1,
      e: '# הוא מצב מנהל. מגיעים אליו עם enable.' },
    { t: 'text', title: 'עוברים בין מצבים', lines: ['קדימה:'],
      code: 'Switch>enable\nSwitch#configure terminal\nSwitch(config)#interface fa0/1\nSwitch(config-if)#' },
    { t: 'text', title: 'ואחורה', lines: [
      'exit: מצב אחד אחורה.', 'end (או Ctrl+Z): ישר חזרה ל-#.', 'disable: מ-# חזרה ל->.'] },
    { t: 'check', q: 'אתם ב-Switch(config-if)#. איזו פקודה מחזירה ישר ל-Switch#?', o: ['exit', 'end', 'disable', 'enable'], c: 1,
      e: 'end (או Ctrl+Z) קופצת ישר ל-#. exit חוזרת רק צעד אחד, ל-(config)#.' },
    { t: 'text', title: 'עזרה וקיצורים', lines: [
      '? מציג את האפשרויות. Tab משלים מילה. החץ למעלה מחזיר פקודה קודמת.',
      'אפשר לקצר כל מילה, כל עוד הקיצור ייחודי:'], code: 'en       = enable\nconf t   = configure terminal\nint fa0/1 = interface fastEthernet 0/1' },
    { t: 'text', title: 'כשמשהו לא בסדר', lines: ['IOS עונה בהודעות קבועות:'],
      code: '% Incomplete command.        חסר המשך לפקודה\n% Invalid input detected     מילה לא מוכרת (ה-^ מסמן איפה)\n% Ambiguous command          הקיצור לא ייחודי' },
    { t: 'check', q: 'קיבלתם "% Incomplete command." מה חסר?', o: ['סיסמה', 'המשך הפקודה: עוד מילה או ערך', 'כבל קונסול', 'שמירה'], c: 1,
      e: 'הפקודה התחילה נכון אבל לא נגמרה. רווח ו-? יראו מה חסר.' },
  ],
  quiz: [
    { q: 'איזו פקודה מעבירה מ-Switch> ל-Switch#?', o: ['configure terminal', 'enable', 'end', 'exit'], c: 1, e: 'enable (או en).' },
    { q: 'איזה סימן מציין מצב הגדרות כלליות?', o: ['Switch>', 'Switch#', 'Switch(config)#', 'Switch(config-if)#'], c: 2, e: '(config)# = Global Config.' },
    { q: 'מה עושה הפקודה exit במצב (config)#?', o: ['מכבה את המתג', 'חוזרת צעד אחד, ל-#', 'שומרת', 'יוצאת מ-IOS'], c: 1, e: 'exit חוזרת מצב אחד אחורה.' },
    { q: 'מה הקיצור של configure terminal?', o: ['ct', 'conf t', 'config', 'term'], c: 1, e: 'conf t. כל מילה מקוצרת, כל עוד הקיצור ייחודי.' },
    { q: 'מה מציג ? בסוף שורה?', o: ['את האפשרויות להמשך', 'את הסיסמה', 'את השעה', 'מוחק את השורה'], c: 0, e: '? = עזרה: מה אפשר להקליד כאן.' },
    { q: 'הקלדתם "co" וקיבלתם % Ambiguous command. למה?', o: ['הפקודה לא קיימת', 'יש כמה פקודות שמתחילות ב-co', 'חסרה סיסמה', 'המתג כבוי'], c: 1,
      e: 'configure ו-copy מתחילות שתיהן ב-co: צריך עוד אותיות.' },
  ],
  game: 'ladder'
},
{
  id: 2, n: 25, title: 'הגדרות בסיס ושמירה', opens: 'שתי המכסחות (Push / Ride-on mower)',
  cards: [
    { t: 'text', title: 'שם ובאנר', lines: ['במצב (config)#:'],
      code: 'Switch(config)#hostname SW1\nSW1(config)#banner motd $ Authorized only! $' ,
      after: ['הסימן משתנה מיד לשם החדש. בבאנר: אותו תו בהתחלה ובסוף.'] },
    { t: 'text', title: 'ארבע הסיסמאות', lines: ['כל סיסמה שומרת על דלת אחרת:'],
      code: 'line console 0 + password + login   הכניסה בכבל\nline vty 0 4  + password + login    הכניסה מרחוק (Telnet/SSH)\nenable secret class                 הכניסה למצב #\nservice password-encryption         הצפנת הסיסמאות בקובץ' },
    { t: 'check', q: 'הגדרתם password בקו הקונסול, אבל לא login. מה יקרה?', o: ['הסיסמה תיבדק', 'הסיסמה לא תיבדק', 'המתג יינעל', 'הסיסמה תימחק'], c: 1,
      e: 'password קובעת את הסיסמה, ו-login מחייבת לבדוק אותה. בלי login: נכנסים בלי סיסמה.' },
    { t: 'text', title: 'secret מנצח', lines: [
      'enable password שומרת סיסמה גלויה. enable secret מוצפנת חזק.',
      'אם הגדרתם את שתיהן, רק ה-secret נבדקת.'] },
    { t: 'check', q: 'הגדירו enable password 1234 וגם enable secret class. מה תעבוד?', o: ['1234', 'class', 'שתיהן', 'אף אחת'], c: 1,
      e: 'כשיש enable secret, היא קובעת.' },
    { t: 'text', title: 'סיסמה טובה', lines: ['יותר מ-8 תווים, אותיות גדולות וקטנות ומספרים.', 'לא אותה סיסמה בכל רכיב, ולא Password, Admin או 1234.'] },
    { t: 'text', title: 'שמירה, reload ואיפוס', lines: [
      'reload מאתחל: RAM נמחק, ו-startup-config נטען מחדש. מה שלא שמרתם, אבד.',
      'איפוס להגדרות היצרן (במצב #):'], code: 'erase startup-config\ndelete flash:vlan.dat\nreload          ← ועונים no לשמירה' },
    { t: 'check', q: 'שיניתם את השם ל-R2, לא שמרתם, ועשיתם reload. איך יעלה המתג?', o: ['בשם R2', 'עם השם האחרון ששמרתם', 'בלי IOS', 'בלי חשמל'], c: 1,
      e: 'R2 היה רק ב-RAM. reload טוען את startup-config, שבו השם הישן.' },
  ],
  quiz: [
    { q: 'איזו פקודה משנה את שם המתג?', o: ['name SW1', 'hostname SW1', 'banner SW1', 'set name SW1'], c: 1, e: 'hostname SW1, במצב (config)#.' },
    { q: 'איזו סיסמה מגינה על הכניסה מרחוק?', o: ['line console 0', 'line vty 0 4', 'enable secret', 'banner motd'], c: 1, e: 'VTY = הקווים הווירטואליים של Telnet ו-SSH.' },
    { q: 'מה עושה service password-encryption?', o: ['מוחקת סיסמאות', 'מצפינה את הסיסמאות שבקובץ ההגדרות', 'מחליפה סיסמאות', 'מבטלת סיסמאות'], c: 1,
      e: 'כך מי שרואה show run לא יקרא את הסיסמאות בגלוי.' },
    { q: 'בלי הפקודה login, סיסמת הקונסול לא נבדקת.', o: ['נכון', 'לא נכון'], c: 0, e: 'נכון: login מחייבת לבדוק את הסיסמה.' },
    { q: 'איזו סיסמה היא החזקה ביותר?', o: ['1234', 'Password', 'Gr4ss-Hill-77', 'admin'], c: 2, e: 'ארוכה, עם אותיות גדולות וקטנות, מספרים וסימן.' },
    { q: 'מה מוחקת הפקודה erase startup-config?', o: ['את IOS', 'את ההגדרות השמורות ב-NVRAM', 'את RAM', 'את ROM'], c: 1, e: 'היא מוחקת את startup-config. אחרי reload המתג עולה נקי.' },
  ],
  game: 'order'
},
{
  id: 3, n: 26, title: 'IP למתג (SVI) ופקודות show', opens: 'רחפנים, לייזר וחור שחור',
  cards: [
    { t: 'text', title: 'כתובת למחשב', lines: [
      'למחשב נותנים כתובת IP, מסכה ושער: ידנית (Static) או אוטומטית (DHCP).',
      'בודקים ב-ipconfig (ו-ipconfig /all מראה גם MAC, DHCP ו-DNS).'] },
    { t: 'text', title: 'כתובת לממשק של נתב', lines: ['לכל ממשק של נתב כתובת משלו. בנתב הממשקים כבויים בהתחלה!'],
      code: 'R1(config)#interface g0/0\nR1(config-if)#ip address 192.168.1.1 255.255.255.0\nR1(config-if)#no shutdown' },
    { t: 'text', title: 'SVI: כתובת למתג', lines: [
      'מתג עובד בשכבה 2 ולא צריך IP כדי להעביר מסגרות.',
      'אבל כדי לנהל אותו מרחוק (Telnet/SSH/ping) נותנים לו כתובת על ממשק וירטואלי: SVI.'],
      code: 'SW1(config)#interface vlan 1\nSW1(config-if)#ip address 192.168.1.2 255.255.255.0\nSW1(config-if)#no shutdown\nSW1(config-if)#exit\nSW1(config)#ip default-gateway 192.168.1.1' },
    { t: 'check', q: 'ל-SW1 יש SVI והוא עונה לפינג מהרשת שלו, אבל לא מרשת אחרת. מה חסר?', o: ['no shutdown בפורט', 'ip default-gateway', 'סיסמת enable', 'banner'], c: 1,
      e: 'כמו מחשב: כדי לענות לרשת אחרת, המתג צריך שער ברירת מחדל.' },
    { t: 'text', title: 'פקודות show', lines: ['במצב #:'],
      code: 'show ip interface brief   סיכום: כתובת ומצב לכל ממשק\nshow running-config       ההגדרות שרצות (RAM)\nshow startup-config       ההגדרות השמורות (NVRAM)\nshow version              מידע על הרכיב וה-IOS\nshow ip route             טבלת הניתוב (בנתב)' },
    { t: 'text', title: 'קוראים show ip int brief', lines: ['שתי עמודות אחרונות: Status (שכבה 1) ו-Protocol (שכבה 2).'],
      code: 'Interface   IP-Address    Status                Protocol\nGig0/0      192.168.1.1   up                    up\nGig0/1      unassigned    administratively down down\nVlan1       192.168.1.2   up                    up' ,
      after: ['administratively down = מישהו כיבה בפקודה shutdown. התיקון: no shutdown בממשק.', 'up / down = הממשק דלוק אבל אין קישור (כבל, או הצד השני).'] },
    { t: 'check', q: 'ב-show ip interface brief כתוב "administratively down". מה עושים?', o: ['מחליפים כבל', 'no shutdown בממשק', 'reload', 'ip default-gateway'], c: 1,
      e: 'administratively down = כובה בפקודה. בממשק: no shutdown.' },
  ],
  quiz: [
    { q: 'מה זה SVI?', o: ['כבל מיוחד', 'ממשק וירטואלי שנותן למתג כתובת IP', 'סוג של נתב', 'פקודת show'], c: 1, e: 'Switch Virtual Interface, למשל interface vlan 1.' },
    { q: 'איזו פקודה מציגה כתובת ומצב לכל ממשק?', o: ['show version', 'show ip interface brief', 'show running-config', 'show ip route'], c: 1, e: 'show ip int brief: סיכום הממשקים.' },
    { q: 'למה ממשק חדש בנתב לא עובד אחרי ip address?', o: ['חסר no shutdown', 'חסר banner', 'חסר hostname', 'חסר write'], c: 0, e: 'בנתב הממשקים כבויים כברירת מחדל: צריך no shutdown.' },
    { q: 'מה מציגה show running-config?', o: ['את ההגדרות השמורות ב-NVRAM', 'את ההגדרות שרצות עכשיו ב-RAM', 'את ה-IOS', 'את הנוריות'], c: 1, e: 'running = מה שרץ עכשיו, ב-RAM.' },
    { q: 'איזו פקודה נותנת למתג שער ברירת מחדל?', o: ['ip route', 'ip default-gateway 192.168.1.1', 'default router', 'gateway on'], c: 1, e: 'ip default-gateway, במצב (config)#.' },
    { q: 'ממשק מופיע "up / down". מה הכי סביר?', o: ['כובה בפקודה', 'דלוק, אבל אין קישור תקין בצד השני', 'הכול תקין', 'אין לו IP'], c: 1,
      e: 'Status up = הממשק דלוק. Protocol down = הקישור לא עובד (כבל, הצד השני).' },
  ],
  game: 'detective'
}];

/* Console tasks: one per tool tier (1..8) plus the finale (9). The console keeps its mode between purchases. */
window.TG_TASKS = {
  1: { goal: 'עברו ממצב משתמש (>) למצב מנהל (#).', hint: 'enable (או בקיצור en)', mode: 'user', need: 'enable' },
  2: { goal: 'שמרו את ההגדרות מ-RAM ל-NVRAM, כדי שלא יימחקו בכיבוי.', hint: 'copy running-config startup-config (או write)', mode: 'priv', need: 'save' },
  3: { goal: 'היכנסו למצב הגדרות כלליות: (config)#.', hint: 'configure terminal (או conf t)', mode: 'priv', need: 'conft' },
  4: { goal: 'תנו למתג שם חדש (למשל Meadow).', hint: 'hostname Meadow', mode: 'config', need: 'hostname' },
  5: { goal: 'הגנו על מצב המנהל בסיסמה מוצפנת.', hint: 'enable secret <סיסמה>', mode: 'config', need: 'secret' },
  6: { goal: 'היכנסו לממשק הווירטואלי של המתג: SVI של VLAN 1.', hint: 'interface vlan 1', mode: 'config', need: 'svi' },
  7: { goal: 'תנו ל-SVI כתובת: 192.168.1.2 עם מסכה 255.255.255.0.', hint: 'ip address 192.168.1.2 255.255.255.0', mode: 'if', need: 'ipaddr' },
  8: { goal: 'הדליקו את הממשק (שלא יהיה administratively down).', hint: 'no shutdown', mode: 'if', need: 'noshut' },
  9: { goal: 'הגבעה נקייה! לפני שהמחשב נכבה: חזרו ל-# ושמרו את ההגדרות, אחרת הכול יימחק.', hint: 'end ואז write (או copy running-config startup-config)', mode: 'if', need: 'save' },
};
