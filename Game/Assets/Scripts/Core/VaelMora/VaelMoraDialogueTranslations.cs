using System;
using System.Collections.Generic;

namespace PlanetDiscover.Core.VaelMora
{
    /// <summary>
    /// Traduções nativas completas para PT (Português Europeu), FR (Français), AL (Deutsch), CH (中文) e AR (العربية)
    /// de todas as falas, rubricas (direções de cena), aberturas/encerramentos e nomes de falantes de Vael-Mora.
    /// BR e EN vêm diretamente de <see cref="VaelMoraDialogueCatalog"/>.
    /// </summary>
    public static class VaelMoraDialogueTranslations
    {
        private readonly struct Pack5
        {
            public readonly string Pt, Fr, Al, Ch, Ar;
            public Pack5(string pt, string fr, string al, string ch, string ar)
            {
                Pt = pt; Fr = fr; Al = al; Ch = ch; Ar = ar;
            }
            public string Get(GameLanguage lang)
            {
                switch (lang)
                {
                    case GameLanguage.PT: return Pt;
                    case GameLanguage.FR: return Fr;
                    case GameLanguage.AL: return Al;
                    case GameLanguage.CH: return Ch;
                    case GameLanguage.AR: return Ar;
                    default: return null;
                }
            }
        }

        private static Pack5 P(string pt, string fr, string al, string ch, string ar) => new Pack5(pt, fr, al, ch, ar);

        private static readonly Dictionary<string, Pack5> ByKey = new Dictionary<string, Pack5>(StringComparer.OrdinalIgnoreCase)
        {
            // ---- Falantes ----
            ["speaker:Gigante Árvore"] = P("Gigante Árvore", "Arbre Géant", "Baumriese", "巨树守护者", "العملاق الشجري"),
            ["speaker:Cabeça do Passado"] = P("Cabeça do Passado", "Tête du Passé", "Haupt der Vergangenheit", "过去之首", "رأس الماضي"),
            ["speaker:Cabeça do Presente"] = P("Cabeça do Presente", "Tête du Présent", "Haupt der Gegenwart", "现在之首", "رأس الحاضر"),
            ["speaker:Cabeça do Futuro"] = P("Cabeça do Futuro", "Tête du Futur", "Haupt der Zukunft", "未来之首", "رأس المستقبل"),
            ["speaker:Portador"] = P("Portador", "Porteur", "Träger", "持有者", "الحامل"),

            // ---- Aberturas e Encerramentos (Stage / OutroStage) ----
            ["stage:vaelmora.cena1"] = P(
                "A rampa da nave desce. Vapor verde sobe do rio à frente; o Portão de Luz ao longe parece um arco de pedra morto no meio das pontes, enquanto um brilho solar distante pulsa antes da Ponte Sul.",
                "La rampe du vaisseau s'abaisse. Une vapeur verte s'élève de la rivière devant eux ; au loin, la Porte de Lumière ressemble à une arche de pierre éteinte entre les ponts, tandis qu'une lueur solaire lointaine pulse avant le Pont Sud.",
                "Die Rampe des Schiffs senkt sich. Grüner Dampf steigt vom Fluss voraus auf; in der Ferne wirkt das Lichttor wie ein erloschener Steinbogen zwischen den Brücken, während vor der Südbrücke ein fernes Sonnenleuchten pulsiert.",
                "飞船舷梯缓缓放下。前方河面升起绿色蒸汽，远处的圣光之门宛如桥梁中央一座熄灭的石拱，而南桥之前正有一抹遥远的耀金光辉在脉动。",
                "تنخفض منحدرة السفينة. يتصاعد بخار أخضر من النهر أمامهم؛ وفي البعيد تبدو بوابة النور كقوس حجري خامد وسط الجسور، بينما ينبض وهج شمسي بعيد قبل الجسر الجنوبي."),
            ["stage:vaelmora.encontro_aurelia"] = P(
                "Entre as colunas partidas antes da Ponte Sul, uma guerreira de armadura dourada mantém uma barreira solar contra a névoa ácida, estudando o Portão de Luz ao longe.",
                "Entre les colonnes brisées avant le Pont Sud, une guerrière en armure dorée maintient une barrière solaire contre la brume acide, tout en observant la Porte de Lumière au loin.",
                "Zwischen den zerbrochenen Säulen vor der Südbrücke hält eine Kriegerin in goldener Rüstung eine Sonnenbarriere gegen den Säurenebel aufrecht und mustert das ferne Lichttor.",
                "在南桥前的断柱之间，一位身披金色铠甲的女战士正撑起烈阳屏障抵御酸雾，同时遥望着远处的圣光之门。",
                "بين الأعمدة المحطمة قبل الجسر الجنوبي، تحافظ محاربة بدرع ذهبي على حاجز شمسي ضد الضباب الحمضي، وهي تتأمل بوابة النور في البعيد."),
            ["stage:vaelmora.cena2"] = P(
                "[Portador] aciona o Anel pela primeira vez dentro do Salão Octogonal. Num estalo seco, o ácido desaparece, o teto de mármore fecha-se acima deles e a luz muda para ouro limpo.",
                "[Portador] active l'Anneau pour la première fois dans la Salle Octogonale. Dans un claquement sec, l'acide disparaît, le plafond de marbre se referme au-dessus d'eux et la lumière devient d'un or pur.",
                "[Portador] aktiviert den Ring zum ersten Mal in der Achteckigen Halle. Mit einem trockenen Knacken verschwindet die Säure, die Marmordecke schließt sich über ihnen und das Licht wird zu reinem Gold.",
                "[Portador] 在八角大厅中首次启动指环。一声脆响后，酸液瞬间消失，大理石穹顶在头顶合拢，光线化为澄澈的金色。",
                "يُفعّل [Portador] الخاتم لأول مرة داخل القاعة المثمنة. مع فرقعة جافة يختفي الحمض، وينغلق السقف الرخامي فوقهم، ويتحول الضوء إلى ذهب صافٍ."),
            ["stage:vaelmora.cena3"] = P(
                "O colosso vegetal ergue galhos de vidro e casca pesada, pronto para esmagar o solo — até a lâmina de [Portador] vibrar com o Cristal da Gênese Viva trazido de Khar-Dûn.",
                "Le colosse végétal lève des branches de verre et d'écorce lourde, prêt à écraser le sol — jusqu'à ce que la lame de [Portador] vibre avec le Cristal de la Genèse Vivante rapporté de Khar-Dûn.",
                "Der Pflanzenkoloss hebt Äste aus Glas und schwerer Rinde, bereit den Boden zu zerschmettern — bis die Klinge von [Portador] mit dem Lebendigen Genesis-Kristall aus Khar-Dûn in Resonanz gerät.",
                "植物巨像举起玻璃枝干与厚重树皮，正欲砸碎大地——直到 [Portador] 的利刃与从卡尔敦带来的活性创世水晶产生共鸣。",
                "يرفع العملاق النباتي أغصاناً من الزجاج واللحاء الثقيل مستعداً لسحق الأرض — حتى يهتز نصل [Portador] متناغماً مع بلورة التكوين الحيّة القادمة من خار-دون."),
            ["outro:vaelmora.cena3"] = P(
                "Ao purificar os 3 focos e regressar sem agredir o colosso, o Gigante abre o peito de casca e deposita a Chave 1 no chão.",
                "Après avoir purifié les 3 foyers et être revenus sans frapper le colosse, le Géant ouvre son torse d'écorce et dépose la Clé 1 sur le sol.",
                "Nachdem die 3 Herde gereinigt wurden, ohne den Koloss anzugreifen, öffnet der Riese seine Rindenbrust und legt Schlüssel 1 auf den Boden.",
                "净化了3处酸源且未伤害巨像后，巨树缓缓张开树皮胸膛，将第一把钥匙轻放在地上。",
                "بعد تطهير البؤر الثلاث والعودة دون مهاجمة العملاق، يفتح الشجري صدره المصنوع من اللحاء ويضع المفتاح الأول على الأرض."),
            ["stage:vaelmora.cena4"] = P(
                "Três pescoços colossais descem das colunas partidas, cercando o grupo em semicírculo. Cada cabeça fala com uma cadência própria — Passado é melancólica, Presente é cínica e direta, Futuro é calma e cortante.",
                "Trois cous colossaux descendent des colonnes brisées, encerclant le groupe en demi-cercle. Chaque tête parle sur un rythme différent — le Passé est mélancolique, le Présent cynique et direct, le Futur calme et tranchant.",
                "Drei kolossale Hälse gleiten von den zerbrochenen Säulen herab und umzingeln die Gruppe im Halbkreis. Jeder Kopf spricht in eigenem Takt — Vergangenheit melancholisch, Gegenwart zynisch und direkt, Zukunft ruhig und scharf.",
                "三条巨大的蛇颈从断柱上垂下，半圆形围住小队。每颗头颅语调各异——过去忧郁，现在冷嘲直率，未来平静而锋利。",
                "تنحدر ثلاث أعناق هائلة من الأعمدة المحطمة محاصرة الفريق في نصف دائرة. يتحدث كل رأس بإيقاع مختلف — الماضي حزين، والحاضر ساخر ومباشر، والمستقبل هادئ وحاد."),
            ["outro:vaelmora.cena4"] = P(
                "Aprovado no Tribunal ([Portador] projeta a Memória do Templo pelo Anel).",
                "Approuvé par le Tribunal ([Portador] projette la Mémoire du Temple grâce à l'Anneau).",
                "Vom Tribunal anerkannt ([Portador] projiziert die Erinnerung des Tempels durch den Ring).",
                "通过三首审判（[Portador] 通过指环投射出神殿记忆）。",
                "تم القبول في المحكمة (يُسقط [Portador] ذكرى المعبد عبر الخاتم)."),
            ["stage:vaelmora.cena5"] = P(
                "Sob a bolha de luz no fundo do rio ácido, o colosso gelatinoso pulsa entre verde-néon e nebulosa violeta. Não fala — emite graves profundos que vibram no peito de todos, enquanto espinhos de cristal instáveis faíscam no seu interior.",
                "Sous la bulle de lumière au fond de la rivière acide, le colosse gélatineux pulse entre vert néon et nébuleuse violette. Il ne parle pas — il émet des basses profondes qui vibrent dans leur poitrine, tandis que des épines de cristal instables crépitent en lui.",
                "Unter der Lichtblase am Grund des Säureflusses pulsiert der gallertartige Koloss zwischen Neongrün und violettem Nebel. Er spricht nicht — tiefe Bässe vibrieren in ihrer Brust, während instabile Kristalldornen in seinem Inneren funken.",
                "在酸河底部的光泡之下，胶质巨像在霓虹绿与紫星云间脉动。它不会说话，只发出震动胸腔的低鸣，体内不稳定的水晶尖刺不断迸出火花。",
                "تحت فقاعة الضوء في قاع النهر الحمضي، ينبض العملاق الهلامي بين الأخضر النيوني والسديم البنفسجي. لا يتكلم — بل يُصدر ترددات عميقة تهز الصدور بينما تومض أشواك بلورية غير مستقرة داخله."),
            ["outro:vaelmora.cena5"] = P(
                "Após estabilizar os 4 cristais, o brilho agressivo do Slime baixa para um ciano tranquilo. Um tentáculo translúcido ergue a Chave 3 limpa e fá-la flutuar suavemente até à mão de [Portador].",
                "Une fois les 4 cristaux stabilisés, l'éclat agressif du Slime s'apaise en un cyan serein. Un tentacule translucide soulève la Clé 3 purifiée et la fait flotter doucement jusqu'à la main de [Portador].",
                "Nachdem die 4 Kristalle stabilisiert sind, sinkt das aggressive Leuchten des Schleims zu ruhigem Cyan. Ein durchscheinender Tentakel hebt den reinen Schlüssel 3 empor und lässt ihn sanft in die Hand von [Portador] schweben.",
                "四颗水晶稳定后，史莱姆狂暴的光芒柔和为宁静的青色。一条半透明触手托起洁净的第三把钥匙，缓缓飘落到 [Portador] 手中。",
                "بعد استقرار البلورات الأربع، يهدأ وهج الهلام العنيف إلى لون سماوي هادئ. يرفع مجسّ شفاف المفتاح الثالث النقي ويتركه يطفو بلطف إلى يد [Portador]."),
            ["stage:vaelmora.cena6"] = P(
                "As três chaves encaixam. As linhas douradas percorrem as quatro pontes e o arco central irrompe em luz calma, sem fúria.",
                "Les trois clés s'enclenchent. Des lignes dorées parcourent les quatre ponts et l'arche centrale s'illumine d'une lumière calme, sans fureur.",
                "Die drei Schlüssel rasten ein. Goldene Linien durchziehen die vier Brücken, und der zentrale Bogen erstrahlt in ruhigem Licht ohne Zorn.",
                "三把钥匙严丝合缝地嵌入。金色光纹流过四座桥梁，中央拱门绽放出平静而温和的光芒。",
                "تستقر المفاتيح الثلاثة في مكانها. تسري الخطوط الذهبية عبر الجسور الأربعة، وينفجر القوس المركزي بنور هادئ بلا غضب."),

            // ---- Rubricas (Stage Directions) ----
            ["dir:vaelmora.cena1.01"] = P("já com a mão junto ao punho da espada, a observar o horizonte", "la main déjà près de la garde de son épée, scrutant l'horizon", "die Hand bereits am Schwertgriff, den Horizont musternd", "手已搭在剑柄旁，凝视着地平线", "وقد اقتربت يده بالفعل من مقبض سيفه، يراقب الأفق"),
            ["dir:vaelmora.cena1.02"] = P("aponta para o arco apagado no cruzamento das pontes", "désigne l'arche éteinte au croisement des ponts", "zeigt auf den erloschenen Bogen an der Brückenkreuzung", "指向桥梁交汇处熄灭的拱门", "يشير إلى القوس الخامد عند تقاطع الجسور"),
            ["dir:vaelmora.cena1.03"] = P("observa o posto de escaneamento e a estrada de colunas rumo a norte", "observe le poste de balayage et la route bordée de colonnes vers le nord", "mustert den Scan-Posten und die Säulenstraße Richtung Norden", "打量着扫描站以及通往北方的石柱大道", "يراقب محطة المسح وطريق الأعمدة المتجه شمالاً"),
            ["dir:vaelmora.aurelia.01"] = P("vira-se em guarda com a lança solar, depois baixa a arma ao notar o brilho do Anel", "se tourne en garde avec sa lance solaire, puis abaisse son arme en remarquant l'éclat de l'Anneau", "dreht sich mit erhobenem Sonnenspeer in Abwehrhaltung um, senkt die Waffe jedoch, als sie das Leuchten des Rings bemerkt", "手持烈阳长矛戒备转身，注意到指环微光后放下了武器", "تستدير متأهبة برمحها الشمسي، ثم تخفض سلاحها حين تلاحظ توهج الخاتم"),
            ["dir:vaelmora.aurelia.02"] = P("mantém a postura firme, avaliando a armadura solar", "garde une posture ferme tout en jaugeant l'armure solaire", "bleibt standhaft und mustert die Sonnenrüstung", "稳住身姿，审视着那身烈阳铠甲", "يحافظ على وقفته الثابتة وهو يتفحص الدرع الشمسي"),
            ["dir:vaelmora.aurelia.03"] = P("aponta para o Portão de Luz sobre o rio ácido", "désigne la Porte de Lumière au-dessus de la rivière acide", "zeigt auf das Lichttor über dem Säurefluss", "指向酸河之上的圣光之门", "تشير إلى بوابة النور فوق النهر الحمضي"),
            ["dir:vaelmora.aurelia.04"] = P("estende a mão em aliança", "tend la main en signe d'alliance", "streckt die Hand zum Bündnis aus", "伸出手以示结盟", "يمد يده في تحالف"),
            ["dir:vaelmora.aurelia.05"] = P("sorriso confiante, girando a lança dourada", "sourire confiant, faisant tournoyer sa lance dorée", "selbstsicheres Lächeln, während sie ihren goldenen Speer kreisen lässt", "露出自信的笑容，旋起金色长矛", "ابتسامة واثقة وهي تدير رمحها الذهبي"),
            ["dir:vaelmora.cena2.01"] = P("dá um passo atrás, quase a tropeçar, olhando para o teto fechado", "recule d'un pas, manquant de trébucher, en fixant le plafond fermé", "macht einen Schritt zurück, stolpert fast und starrt an die geschlossene Decke", "后退一步差点绊倒，抬头盯着合拢的天花板", "تتراجع خطوة وتكاد تتعثر وهي تحدق في السقف المغلق"),
            ["dir:vaelmora.cena2.02"] = P("olha para o próprio pé, onde antes havia uma poça verde, agora mármore polido", "regarde son propre pied, là où se trouvait une flaque verte, désormais du marbre poli", "blickt auf seinen Fuß, wo eben noch eine grüne Lache war — jetzt polierter Marmor", "低头看着脚下——刚才还是绿色酸洼，如今已是光洁大理石", "ينظر إلى قدمه، حيث كانت هناك بركة خضراء قبل لحظة، والآن رخام مصقول"),
            ["dir:vaelmora.cena2.04"] = P("sorriso nervoso", "sourire nerveux", "nervöses Lächeln", "紧张地笑了笑", "ابتسامة متوترة"),
            ["dir:vaelmora.cena3.01"] = P("voz baixa, como madeira a ranger antes de uma tempestade", "voix grave, comme du bois qui craque avant l'orage", "tiefe Stimme, wie knarrendes Holz vor einem Sturm", "声音低沉，如暴风雨前吱嘎作响的古木", "صوت منخفض، كخشب يصرّ قبل العاصفة"),
            ["dir:vaelmora.cena3.01_hostile"] = P("voz baixa, como madeira a ranger antes de uma tempestade", "voix grave, comme du bois qui craque avant l'orage", "tiefe Stimme, wie knarrendes Holz vor einem Sturm", "声音低沉，如暴风雨前吱嘎作响的古木", "صوت منخفض، كخشب يصرّ قبل العاصفة"),
            ["dir:vaelmora.cena3.03"] = P("em voz baixa, pelo canto da boca", "à voix basse, du coin des lèvres", "leise, aus dem Mundwinkel", "压低声音，从嘴角嘀咕", "بصوت خافت من طرف فمه"),
            ["dir:vaelmora.cena3.04"] = P("aponta raízes negras e borbulhantes a afundar na terra em redor da clareira", "désigne des racines noires et bouillonnantes s'enfonçant dans la terre autour de la clairière", "zeigt auf schwarze, brodelnde Wurzeln, die rings um die Lichtung in die Erde sinken", "指向林间空地四周沉入地下的漆黑冒泡根须", "يشير إلى جذور سوداء تغلي وتغوص في التربة حول الفسحة"),
            ["dir:vaelmora.cena3.05"] = P("olha para [Portador]", "regarde [Portador]", "blickt zu [Portador]", "看向 [Portador]", "تنظر إلى [Portador]"),
            ["dir:vaelmora.cena4.04"] = P("semicerra os olhos quando [Portador] projeta a Memória do Templo pelo Anel", "plisse les yeux lorsque [Portador] projette la Mémoire du Temple par l'Anneau", "kneift die Augen zusammen, als [Portador] die Erinnerung des Tempels durch den Ring projiziert", "当 [Portador] 用指环投射出神殿记忆时眯起了眼", "تضيّق عينيها حين يُسقط [Portador] ذكرى المعبد عبر الخاتم"),
            ["dir:vaelmora.cena4.05"] = P("solta uma baforada de vapor, meio contrariada", "lâche une bouffée de vapeur, à moitié contrariée", "stößt eine Dampfwolke aus, halb verärgert", "略带不满地喷出一口蒸汽", "تنفث دفقة من البخار بضيق طفيف"),
            ["dir:vaelmora.cena4.06"] = P("seco", "d'un ton sec", "trocken", "冷淡地", "بنبرة جافة"),
            ["dir:vaelmora.cena4.07"] = P("inclina a fronte e envolve os três numa película brilhante azul-violeta que se absorve na pele", "incline le front et enveloppe les trois d'un film lumineux bleu-violet qui s'absorbe dans la peau", "neigt das Haupt und hüllt die drei in einen schimmernden blau-violetten Film, der in die Haut einzieht", "微微低头，用一层蓝紫微光薄膜笼罩三人并融入皮肤", "تميل جبينها وتغلف الثلاثة بغشاء لامع أزرق بنفسجي يمتصه الجلد"),
            ["dir:vaelmora.cena5.01"] = P("segurando a têmpora", "se tenant la tempe", "hält sich die Schläfe", "按住太阳穴", "ممسكة بصدغها"),
            ["dir:vaelmora.cena5.05"] = P("a rir incrédula", "riant d'incrédulité", "ungläubig lachend", "难以置信地笑了起来", "تضحك غير مصدقة"),
            ["dir:vaelmora.cena6.01"] = P("ajusta a empunhadura, voz baixa e firme", "ajuste sa prise, d'une voix basse et ferme", "fasst den Griff fester, Stimme tief und entschlossen", "握紧剑柄，声音低沉而坚定", "يُحكم قبضته بصوت خافت وحازم"),
            ["dir:vaelmora.cena6.03"] = P("olha uma última vez para a Clareira, o Covil e o Rio", "jette un dernier regard vers la Clairière, l'Antre et la Rivière", "blickt ein letztes Mal auf die Lichtung, den Bau und den Fluss", "最后回望了一眼空地、蛇窟与酸河", "يلقي نظرة أخيرة على الفسحة والوكر والنهر"),
            ["dir:vaelmora.banter.tempo.03"] = P("pausa seca", "pause sèche", "trockene Pause", "冷冷一顿", "توقف جاف"),

            // ---- Falas das Cenas 1..6 ----
            ["vaelmora.cena1.01"] = P(
                "O ácido não é natural daqui. Olha para os pilares no meio do rio — as marcas de corrosão começam à altura do joelho. Este lugar era seco.",
                "L'acide n'est pas natif d'ici. Regarde les piliers dans la rivière — les traces de corrosion commencent à hauteur du genou. Cet endroit était sec autrefois.",
                "Die Säure gehört nicht hierher. Sieh dir die Pfeiler im Fluss an — die Korrosionsspuren beginnen in Kniehöhe. Dieser Ort war einst trocken.",
                "这些酸液并非此地原生。看河里的石柱——腐蚀痕迹从膝盖高度才开始。这里曾经是干涸的。",
                "الحمض ليس أصيلاً في هذا المكان. انظر إلى الأعمدة في النهر — آثار التآكل تبدأ عند مستوى الركبة. كان هذا المكان جافاً يوماً ما."),
            ["vaelmora.cena1.02"] = P(
                "E aquilo no centro não é uma ruína comum. O Anel está a aquecer só de olhar para lá… e há um sinal de luz viva a vir de norte, antes da ponte.",
                "Et ce qui se dresse au centre n'est pas une ruine ordinaire. L'Anneau se réchauffe rien qu'en le regardant… et un signal de lumière vivante provient du nord, avant le pont.",
                "Und das dort in der Mitte ist keine gewöhnliche Ruine. Der Ring wird schon warm, wenn ich nur hinsehe… und ein lebendes Lichtsignal kommt aus dem Norden, noch vor der Brücke.",
                "中央那座也不是普通遗迹。光是看着它，指环就在发烫……而且北边、桥前传来了一道生机盎然的光之信号。",
                "وذاك الشيء في المنتصف ليس أطلالاً عادية. الخاتم يسخن لمجرد النظر إليه… وهناك إشارة نور حيّة قادمة من الشمال، قبل الجسر."),
            ["vaelmora.cena1.03"] = P(
                "Três encaixes vazios no arco… e alguém ainda a resistir lá à frente. Vamos ativar o posto de escaneamento aqui na margem e avançar até à Ponte Sul para descobrir quem está lá.",
                "Trois emplacements vides dans l'arche… et quelqu'un qui tient encore bon là-devant. Activons le poste de balayage ici sur la rive et avançons jusqu'au Pont Sud pour découvrir qui s'y trouve.",
                "Drei leere Fassungen im Bogen… und jemand hält dort vorn noch stand. Aktivieren wir den Scan-Posten hier am Ufer und rücken bis zur Südbrücke vor, um herauszufinden, wer dort ist.",
                "拱门上有三个空槽……而且前面还有人在坚守。我们先启动岸边的扫描站，再向南桥推进，看看是谁在那里。",
                "ثلاث فتحات فارغة في القوس… وهناك من لا يزال يصمد هناك في الأمام. لنُفعّل محطة المسح هنا على الضفة ونتقدم نحو الجسر الجنوبي لنكتشف من هناك."),

            ["vaelmora.aurelia.01"] = P(
                "Esperem… esse pulso no Anel é de ANU. Não são dos invasores! Pensei que ia passar mais uma semana sozinha a segurar esta margem.",
                "Attendez… cette pulsation dans l'Anneau appartient à ANU. Vous n'êtes pas des envahisseurs ! J'ai cru que j'allais passer une semaine de plus à tenir cette rive seule.",
                "Wartet… dieser Puls im Ring stammt von ANU. Ihr gehört nicht zu den Invasoren! Ich dachte schon, ich müsste noch eine Woche allein dieses Ufer halten.",
                "等等……指环上的脉冲属于阿努。你们不是入侵者！我还以为自己还得独自守着这片岸边再撑一周呢。",
                "انتظروا… هذا النبض في الخاتم يعود لـ ANU. أنتم لستم من الغزاة! ظننت أنني سأقضي أسبوعاً آخر بمفردي أحرس هذه الضفة."),
            ["vaelmora.aurelia.02"] = P(
                "Valerius Korr. E este é o Portador. Detetámos a tua assinatura solar desde a praia. O que fazes isolada em Vael-Mora?",
                "Valerius Korr. Et voici le Porteur. Nous avons capté votre signature solaire depuis la rive. Que faites-vous isolée sur Vael-Mora ?",
                "Valerius Korr. Und das ist der Träger. Wir haben deine Sonnensignatur schon vom Ufer aus erfasst. Was machst du allein auf Vael-Mora?",
                "瓦莱里乌斯·科尔。这位是持有者。我们在海岸就侦测到了你的太阳信号。你怎么会孤身困在瓦埃尔-莫拉？",
                "فاليريوس كور. وهذا هو الحامل. رصدنا بصمتك الشمسية منذ الشاطئ. ماذا تفعلين معزولة في فايل-مورا؟"),
            ["vaelmora.aurelia.03"] = P(
                "Sou Aurelia Solis. Vim a rastrear o sinal real de ANU, mas o ácido cortou os caminhos e aquele Portão exige três chaves guardadas por colossos. Sozinha não atravesso nem as pontes nem o Templo a norte.",
                "Je suis Aurelia Solis. Je suivais le signal royal d'ANU, mais l'acide a coupé les routes et cette Porte exige trois clés gardées par des colosses. Seule, je ne peux franchir ni les ponts ni le Temple au nord.",
                "Ich bin Aurelia Solis. Ich folgte dem königlichen Signal von ANU, doch die Säure hat die Wege abgeschnitten, und jenes Tor verlangt drei Schlüssel, die von Kolossen bewacht werden. Allein schaffe ich weder die Brücken noch den Tempel im Norden.",
                "我是奥蕾莉亚·索利斯。我追踪阿努王室信号来到这里，但酸液切断了道路，那座圣门需要三把由巨像守卫的钥匙。单靠我一人，既过不了桥，也闯不过北边的神殿。",
                "أنا أوريليا سوليس. جئت أتتبع الإشارة الملكية لـ ANU، لكن الحمض قطع الطرق وتلك البوابة تتطلب ثلاثة مفاتيح يحرسها عمالقة. بمفردي لا أستطيع عبور الجسور ولا المعبد في الشمال."),
            ["vaelmora.aurelia.04"] = P(
                "Então não atravesses sozinha. Viemos abrir o Portão de Luz — e a tua luz solar vai fazer a diferença lá dentro.",
                "Alors ne traverse pas seule. Nous sommes venus ouvrir la Porte de Lumière — et ta lumière solaire fera toute la différence à l'intérieur.",
                "Dann überquere sie nicht allein. Wir sind gekommen, um das Lichttor zu öffnen — und dein Sonnenlicht wird dort drinnen den Unterschied machen.",
                "那就别独自前行。我们正是为开启圣光之门而来——你的烈阳之力在里面会发挥关键作用。",
                "إذن لا تعبري بمفردك. جئنا لفتح بوابة النور — وضوؤك الشمسي سيصنع الفارق في الداخل."),
            ["vaelmora.aurelia.05"] = P(
                "Feito! Prometo manter-vos aos dois inteiros enquanto o chão não derreter. Vamos mostrar a Vael-Mora o que a luz solar faz a este veneno.",
                "Marché conclu ! Je promets de vous garder tous les deux en un seul morceau tant que le sol ne fond pas. Montrons à Vael-Mora ce que la lumière solaire fait à ce poison.",
                "Abgemacht! Ich verspreche, euch beide heil zu halten, solange der Boden nicht schmilzt. Zeigen wir Vael-Mora, was Sonnenlicht mit diesem Gift anstellt.",
                "一言为定！只要地面不融化，我保证护你们俩周全。让瓦埃尔-莫拉见识一下烈阳之力如何净化这些剧毒吧。",
                "اتفقنا! أعدكم بأن أبقيكما سالمَين ما دامت الأرض لا تذوب. لنُرِ فايل-مورا ما يفعله الضوء الشمسي بهذا السم."),

            ["vaelmora.cena2.01"] = P(
                "Espera… eu sentia o sol na nuca há meio segundo! Onde está o buraco no teto?!",
                "Attendez… je sentais le soleil sur ma nuque il y a une demi-seconde ! Où est passé le trou dans le plafond ?!",
                "Wartet… vor einer halben Sekunde habe ich noch die Sonne im Nacken gespürt! Wo ist das Loch in der Decke hin?!",
                "等等……半秒前我还能感觉到太阳晒在后颈上！天花板上的破洞去哪了？！",
                "انتظروا… كنت أشعر بالشمس على رقبتي قبل نصف ثانية! أين اختفت الفجوة في السقف؟!"),
            ["vaelmora.cena2.02"] = P(
                "Chão seco. Ponte inteira. (ergue a espada devagar) E companhia a vir pelo corredor.",
                "Sol sec. Pont intact. (lève lentement son épée) Et de la compagnie qui arrive dans le couloir.",
                "Trockener Boden. Intakte Brücke. (hebt langsam sein Schwert) Und Gesellschaft kommt den Korridor herunter.",
                "地面干燥。桥梁完好。（缓缓举起剑）而且走廊里来客人了。",
                "أرض جافة. جسر سليم. (يرفع سيفه ببطء) وضيوف قادمون عبر الممر."),
            ["vaelmora.cena2.03"] = P(
                "Não é ilusão. Estamos a caminhar sobre dois dias diferentes ao mesmo tempo. Se algo estiver fechado aqui, vê se já ruiu no Presente.",
                "Ce n'est pas une illusion. Nous marchons sur deux époques différentes en même temps. Si quelque chose est verrouillé ici, vérifie si cela ne s'est pas déjà effondré dans le Présent.",
                "Das ist keine Illusion. Wir gehen gleichzeitig auf zwei verschiedenen Tagen. Wenn hier etwas versperrt ist, prüft, ob es in der Gegenwart bereits eingestürzt ist.",
                "这不是幻觉。我们正同时踩在两个不同的时代上。如果这里有路被封住，看看它在「现在」是不是已经塌了。",
                "ليس وهماً. نحن نسير فوق يومين مختلفين في الوقت نفسه. إن كان شيء مغلقاً هنا، فتحققوا إن كان قد انهار بالفعل في الحاضر."),
            ["vaelmora.cena2.04"] = P(
                "Genial. Se metade do meu corpo desaparecer numa parede de há mil anos, juro que volto para vos assombrar aos dois.",
                "Génial. Si la moitié de mon corps disparaît dans un mur vieux de mille ans, je jure de revenir vous hanter tous les deux.",
                "Genial. Wenn die Hälfte meines Körpers in einer tausend Jahre alten Wand verschwindet, schwöre ich, dass ich euch beide heimsuchen komme.",
                "太妙了。如果我半个身子卡进一千年前的墙里，我发誓做鬼也不会放过你们俩。",
                "رائع. إن اختفى نصف جسدي داخل جدار عمره ألف عام، أُقسم أنني سأعود لمطاردتكما معاً."),

            ["vaelmora.cena3.01"] = P(
                "Mais botas de ferro… mais fogo… (para a meio do gesto, inclinando a copa) Não. Carregas a semente antiga no aço. Por que traria um ladrão a própria seiva de volta?",
                "Encore des bottes de fer… encore du feu… (s'arrête en plein geste, inclinant sa cime) Non. Tu portes l'ancienne graine dans ton acier. Pourquoi un voleur rapporterait-il la sève qu'il a dérobée ?",
                "Noch mehr Eisenstiefel… noch mehr Feuer… (hält mitten in der Bewegung inne und neigt die Krone) Nein. Du trägst den alten Samen im Stahl. Warum sollte ein Dieb den geraubten Saft zurückbringen?",
                "又是铁靴……又是火焰……（动作戛然而止，树冠微倾）不。你的钢铁里带着古老的种子。窃贼为何会把偷走的树液带回来？",
                "مزيد من الأحذية الحديدية… مزيد من النار… (يتوقف في منتصف حركته مائلاً بقمته) لا. أنت تحمل البذرة القديمة في فولاذك. لماذا يعيد لصٌّ العصارة التي سرقها؟"),
            ["vaelmora.cena3.01_hostile"] = P(
                "Mais botas de ferro… mais fogo…",
                "Encore des bottes de fer… encore du feu…",
                "Noch mehr Eisenstiefel… noch mehr Feuer…",
                "又是铁靴……又是火焰……",
                "مزيد من الأحذية الحديدية… مزيد من النار…"),
            ["vaelmora.cena3.02"] = P(
                "Não viemos arrancar nada à força. Precisamos de abrir o Portão no centro do rio — e quem corrompeu esta água também está a matar os restantes mundos.",
                "Nous ne sommes pas venus arracher quoi que ce soit par la force. Nous devons ouvrir la Porte au centre de la rivière — et celui qui a corrompu cette eau tue aussi les autres mondes.",
                "Wir sind nicht gekommen, um etwas mit Gewalt zu rauben. Wir müssen das Tor in der Flussmitte öffnen — und wer dieses Wasser verdorben hat, tötet auch die anderen Welten.",
                "我们不是来强取豪夺的。我们需要打开河中央的圣门——污染这片水域的元凶，也正在毁灭其他世界。",
                "لم نأتِ لننتزع شيئاً بالقوة. نحتاج لفتح البوابة وسط النهر — ومن أفسد هذا الماء يقتل بقية العوالم أيضاً."),
            ["vaelmora.cena3.03"] = P(
                "Se ele decidir pisar-nos, a conversa acaba depressa. Mantém-te pronto.",
                "S'il décide de nous écraser, la discussion va vite tourner court. Tiens-toi prêt.",
                "Wenn er beschließt, uns zu zerquetschen, ist das Gespräch schnell vorbei. Bleib bereit.",
                "如果它决定踩扁我们，这场谈判可就瞬间结束了。做好准备。",
                "إن قرر أن يسحقنا بقدمه فستنتهي المحادثة سريعاً. كن مستعداً."),
            ["vaelmora.cena3.04"] = P(
                "Palavras são folhas secas. O vento leva todas. O veneno desceu até ao meu osso. Há três bolsas a queimar as minhas raízes lá em baixo. Se o teu cristal serve para curar e não só para cortar… prova-o. Limpa o que me queima, sem erguer a espada contra mim.",
                "Les mots sont des feuilles mortes. Le vent les emporte tous. Le poison est descendu jusqu'à mes os. Trois poches brûlent mes racines là-dessous. Si ton cristal sait guérir et pas seulement trancher… prouve-le. Purifie ce qui me brûle, sans lever l'épée contre moi.",
                "Worte sind trockenes Laub. Der Wind trägt sie fort. Das Gift ist bis in mein Mark gedrungen. Drei Blasen verbrennen meine Wurzeln dort unten. Wenn dein Kristall heilen und nicht nur schneiden kann… beweise es. Reinige, was mich verbrennt, ohne das Schwert gegen mich zu erheben.",
                "言语不过是枯叶，风一吹便散。毒液已渗入我的骨髓。下面有三处毒囊正灼烧着我的根须。如果你的水晶不止会劈砍，还能治愈……那就证明给我看。净化灼痛之源，且别对我举剑。",
                "الكلمات أوراق جافة تذروها الريح. لقد نزل السم حتى عظامي. هناك ثلاث بؤر تحرق جذوري في الأسفل. إن كانت بلورتك قادرة على الشفاء لا القطع فحسب… فأثبت ذلك. طهّر ما يحرقني دون أن ترفع سيفك عليّ."),
            ["vaelmora.cena3.05"] = P(
                "Feito. Três focos de ácido, zero golpes na árvore. Depois vemos se madeira velha cumpre promessas.",
                "Marché conclu. Trois poches d'acide, zéro coup sur l'arbre. On verra ensuite si le vieux bois tient ses promesses.",
                "Abgemacht. Drei Säureherde, kein Schlag gegen den Baum. Danach sehen wir, ob altes Holz sein Wort hält.",
                "成交。三处酸囊，绝不伤大树分毫。之后再看看老木头守不守信用。",
                "اتفقنا. ثلاث بؤر حمضية، ولا ضربة واحدة للشجرة. وبعدها سنرى إن كان الخشب العتيق يفي بوعوده."),
            ["vaelmora.cena3.06"] = P(
                "Havia eras que não sentia água limpa no fundo da terra. Levem a chave. E quando o Portão abrir… ainda consigo estender as minhas raízes até lá.",
                "Il y avait des âges que je n'avais plus senti d'eau pure au fond de la terre. Prenez la clé. Et quand la Porte s'ouvrira… je peux encore étendre mes racines jusque-là.",
                "Seit Äonen habe ich kein reines Wasser mehr tief in der Erde gespürt. Nehmt den Schlüssel. Und wenn sich das Tor öffnet… reichen meine Wurzeln noch bis dorthin.",
                "多少个纪元没在地下感受过清泉了。拿走钥匙吧。当圣门开启之时……我的根须仍能延伸到那里。",
                "مضت عصور منذ أن شعرت بماء نقي في أعماق الأرض. خذوا المفتاح. وحين تُفتح البوابة… ما زال بوسعي مدّ جذوري حتى هناك."),

            ["vaelmora.cena4.01"] = P(
                "Três bípedes, a cheirar a ferrugem de nave e suor apressado. Vieram pela chave ou vieram morrer?",
                "Trois bipèdes qui sentent la rouille de vaisseau et la sueur pressée. Êtes-vous venus chercher la clé ou êtes-vous venus mourir ?",
                "Drei Zweibeiner, die nach Schiffsrost und hastigem Schweiß riechen. Seid ihr wegen des Schlüssels hier — oder zum Sterben?",
                "三个两脚兽，满身飞船铁锈和焦躁的汗味。你们是来拿钥匙的，还是来送死的？",
                "ثلاثة كائنات على قدمين، تفوح منها رائحة صدأ السفن وعرق العجلة. أتيتم لأجل المفتاح أم أتيتم لتموتوا؟"),
            ["vaelmora.cena4.02"] = P(
                "Calma, irmã… o metal na mão dele tem o timbre da velha corte. Ouvi esse som antes de o céu se rasgar.",
                "Doucement, ma sœur… le métal dans sa main a le timbre de l'ancienne cour. J'ai entendu ce son avant que le ciel ne se déchire.",
                "Ruhig, Schwester… das Metall in seiner Hand hat den Klang des alten Hofes. Ich hörte diesen Ton, bevor der Himmel zerbarst.",
                "冷静些，姐妹……他手中的金属带着旧王庭的音色。我在天空撕裂前听过这声音。",
                "اهدئي يا أختاه… للمعدن في يده رنين البلاط القديم. لقد سمعت هذا الصوت قبل أن تتمزق السماء."),
            ["vaelmora.cena4.03"] = P(
                "E eu já vi o que mãos apressadas fazem quando abrem portões que não compreendem. Não passam sem resposta. Cinco rondas, três vozes. Uma mentira, uma contradição ou um gesto de lâmina — e o veneno decide o resto.",
                "Et j'ai déjà vu ce que font des mains pressées quand elles ouvrent des portes qu'elles ne comprennent pas. Vous ne passerez pas sans répondre. Cinq manches, trois voix. Un mensonge, une contradiction ou un mouvement de lame — et le venin décidera du reste.",
                "Und ich habe gesehen, was hastige Hände anrichten, wenn sie Tore öffnen, die sie nicht verstehen. Ihr kommt nicht ohne Antwort vorbei. Fünf Runden, drei Stimmen. Eine Lüge, ein Widerspruch oder ein Zucken zur Klinge — und das Gift entscheidet den Rest.",
                "而我早已见过急躁之手擅开未知之门的后果。不作答便休想通过。五轮审判，三道声音。一句谎言、一处矛盾，或一丝拔剑之举——余下的就交给毒液裁决。",
                "وقد رأيت ما تفعله الأيدي المتعجلة حين تفتح بوابات لا تفهمها. لن تمروا دون إجابات. خمس جولات، وثلاثة أصوات. كذبة واحدة، أو تناقض واحد، أو حركة نحو النصل — والسمّ يحسم الباقي."),
            ["vaelmora.cena4.04"] = P(
                "Hm. Não querem sentar-se no trono vazio. Só querem estancar a hemorragia.",
                "Hm. Vous ne voulez pas vous asseoir sur le trône vide. Vous voulez seulement arrêter l'hémorragie.",
                "Hm. Ihr wollt nicht auf dem leeren Thron sitzen. Ihr wollt nur die Blutung stillen.",
                "哼。你们并不想坐上空王座，只是想止住这场流血。",
                "همم. أنتم لا تريدون الجلوس على العرش الفارغ. تريدون فقط إيقاف النزيف."),
            ["vaelmora.cena4.05"] = P(
                "Que tédio. Já estava a escolher qual dos três tinha menos armadura para mastigar.",
                "Quel ennui. J'étais déjà en train de choisir lequel des trois avait le moins d'armure à croquer.",
                "Wie langweilig. Ich suchte mir gerade aus, wer von euch dreien am wenigsten Rüstung zum Kauen trägt.",
                "真无聊。我刚才还在挑你们三个里谁的盔甲最少、最好嚼呢。",
                "يا للملل. كنت أختار بالفعل أيّ الثلاثة يرتدي درعاً أقل لأمضغه."),
            ["vaelmora.cena4.06"] = P(
                "A minha armadura sabe pessimamente. Fizeste bem em desistir.",
                "Mon armure a un goût infect. Tu as bien fait d'y renoncer.",
                "Meine Rüstung schmeckt furchtbar. Gut, dass du es dir anders überlegt hast.",
                "我的盔甲难吃得很。你放弃得明智。",
                "طعم درعي سيّئ للغاية. أحسنتِ بالتراجع."),
            ["vaelmora.cena4.07"] = P(
                "Levem a nossa chave — e a Pele de Névoa. Sem ela, o rio lá em baixo derrete-vos os ossos em três segundos. O terceiro irmão dorme no fundo do ácido… e está em sofrimento. Tentem ouvir antes de cortar.",
                "Prenez notre clé — et la Peau de Brume. Sans elle, la rivière en bas fait fondre vos os en trois secondes. Le troisième frère dort au fond de l'acide… et il souffre. Essayez d'écouter avant de frapper.",
                "Nehmt unseren Schlüssel — und die Nebelhaut. Ohne sie schmilzt der Fluss dort unten eure Knochen in drei Sekunden. Das dritte Geschwister schläft auf dem Grund der Säure… und hat Schmerzen. Versucht zuzuhören, bevor ihr zuschlagt.",
                "拿走我们的钥匙——以及「雾之肤」。没有它，下面的酸河三秒就会融化你们的骨头。第三位同胞沉睡在酸液深处……它正承受痛苦。动剑前，试着倾听吧。",
                "خذوا مفتاحنا — وجلد الضباب. بدونه يُذيب النهر في الأسفل عظامكم في ثلاث ثوانٍ. الشقيق الثالث نائم في قاع الحمض… وهو يتألم. حاولوا الإصغاء قبل أن تقطعوا."),

            ["vaelmora.cena5.01"] = P(
                "Isto… não é um rugido. Ele está a chiar como um motor fora de rotação.",
                "Ce… n'est pas un rugissement. Il grince comme un moteur hors de cadence.",
                "Das… ist kein Brüllen. Es pfeift wie ein Motor, der aus dem Takt läuft.",
                "这……不是咆哮。它在像失调的引擎一样嘶鸣。",
                "هذا… ليس زئيراً. إنه يئزّ مثل محرك خرج عن توازنه."),
            ["vaelmora.cena5.02"] = P(
                "Olha para os quatro cristais cravados nas paredes da lagoa. Estão fora de fase — cada pulso que sai dali rasga-lhe o núcleo por dentro.",
                "Regardez les quatre cristaux plantés dans les parois du bassin. Ils sont déphasés — chaque impulsion déchire son noyau de l'intérieur.",
                "Seht die vier Kristalle in den Wänden der Lagune. Sie sind phasenverschoben — jeder Impuls reißt seinen Kern von innen auf.",
                "看嵌在池壁上的四颗水晶。它们相位错乱了——每次脉冲都在从内部撕裂它的核心。",
                "انظروا إلى البلورات الأربع المغروسة في جدران البحيرة. إنها خارج الطور — كل نبضة تخرج منها تمزّق نواته من الداخل."),
            ["vaelmora.cena5.03"] = P(
                "Então não está a defender o território. Está a tentar arrancar uma farpa gigante do próprio estômago.",
                "Donc il ne défend pas son territoire. Il essaie d'arracher une écharde géante de son propre ventre.",
                "Dann verteidigt es nicht sein Revier. Es versucht, sich einen riesigen Splitter aus dem eigenen Bauch zu reißen.",
                "所以它并非在保卫领地，而是在试图把一根巨刺从自己肚子里拔出来。",
                "إذن هو لا يدافع عن أرضه. إنه يحاول انتزاع شظية عملاقة من معدته."),
            ["vaelmora.cena5.04"] = P(
                "Se eu estabilizar a frequência dos quatro cristais com a espada, sem atingir o núcleo dele, a pressão desce. Cobertura na água, nada de golpes diretos no grandalhão.",
                "Si je stabilise la fréquence des quatre cristaux avec mon épée, sans toucher son noyau, la pression retombera. Couverture dans l'eau, aucun coup direct sur le géant.",
                "Wenn ich die Frequenz der vier Kristalle mit dem Schwert stabilisiere, ohne seinen Kern zu treffen, fällt der Druck ab. Deckung im Wasser, keine direkten Treffer auf den Großen.",
                "只要我用剑稳定那四颗水晶的频率而不伤到它的核心，压力就会下降。在水里找掩护，别直接攻击这家伙。",
                "إن قمتُ بتثبيت تردد البلورات الأربع بسيفي دون إصابة نواته، فسينخفض الضغط. احتموا في الماء، ولا ضربات مباشرة على العملاق."),
            ["vaelmora.cena5.05"] = P(
                "Acabámos de fazer amizade com uma gelatina espacial de dez metros. Ninguém na galáxia vai acreditar nisto.",
                "On vient de se lier d'amitié avec une gelée spatiale de dix mètres. Personne dans la galaxie ne va croire ça.",
                "Wir haben uns gerade mit einem zehn Meter großen Weltraum-Gelee angefreundet. Das glaubt uns niemand in der Galaxis.",
                "我们刚和一只十米高的太空果冻交了朋友。全银河系都不会有人相信的。",
                "لقد صادقنا للتو هلاماً فضائياً بطول عشرة أمتار. لن يصدّق أحد في المجرة هذا الأمر."),

            ["vaelmora.cena6.01"] = P(
                "Sem mapa do outro lado. Respirem fundo antes de sacar.",
                "Pas de carte de l'autre côté. Prenez une grande inspiration avant de dégainer.",
                "Keine Karte auf der anderen Seite. Atmet tief durch, bevor ihr zieht.",
                "门那头没有地图。拔剑前深吸一口气。",
                "لا خريطة على الجانب الآخر. خذوا نفساً عميقاً قبل استلال أسلحتكم."),
            ["vaelmora.cena6.02"] = P(
                "Se o Guardião do Cristal tiver metade do tamanho dos três que acabámos de conhecer, voto por negociar primeiro desta vez.",
                "Si le Gardien du Cristal fait ne serait-ce que la moitié de la taille des trois qu'on vient de rencontrer, je vote pour négocier d'abord cette fois.",
                "Wenn der Kristallwächter auch nur halb so groß ist wie die drei, die wir gerade getroffen haben, stimme ich diesmal für Verhandlungen zuerst.",
                "要是水晶守护者有刚才那三位一半大，我提议这次先谈判。",
                "إن كان حارس البلورة بنصف حجم الثلاثة الذين قابلناهم للتو، فأنا أصوّت للتفاوض أولاً هذه المرة."),
            ["vaelmora.cena6.03"] = P(
                "Ele não vai negociar. Mas não entrámos sozinhos neste planeta. Vamos.",
                "Il ne négociera pas. Mais nous ne sommes pas venus seuls sur cette planète. Allons-y.",
                "Er wird nicht verhandeln. Aber wir sind nicht allein auf diesen Planeten gekommen. Gehen wir.",
                "它不会谈判的。但我们并不是孤身踏上这颗星球的。走吧。",
                "لن يتفاوض. لكننا لم ندخل هذا الكوكب وحدنا. هيا بنا."),

            // ---- Banters ----
            ["vaelmora.banter.bosque.01"] = P(
                "Já repararam que quando o vento passa nestas árvores parece um monte de taças a bater? Dá vontade de andar em bicos de pés.",
                "Vous avez remarqué que quand le vent passe dans ces arbres, on dirait des verres qui s'entrechoquent ? Ça donne envie de marcher sur la pointe des pieds.",
                "Habt ihr bemerkt, dass es klingt wie klirrende Gläser, wenn der Wind durch diese Bäume weht? Man will fast auf Zehenspitzen gehen.",
                "你们注意到了吗，风吹过这些树时像一堆玻璃杯叮当作响？我都想踮起脚尖走了。",
                "هل لاحظتم أن الريح حين تمر بهذه الأشجار تبدو كأكواب زجاجية تتقارع؟ تجعلني أرغب في السير على أطراف أصابعي."),
            ["vaelmora.banter.bosque.02"] = P(
                "Anda mesmo. Vidro partido denuncia a nossa posição a cem metros.",
                "Fais-le. Du verre brisé trahit notre position à cent mètres.",
                "Tu das ruhig. Zerbrochenes Glas verrät unsere Position auf hundert Meter.",
                "那就踮着走。碎玻璃声在一百米外就能暴露我们的位置。",
                "افعلي ذلك فعلاً. الزجاج المكسور يكشف موقعنا من على بُعد مئة متر."),
            ["vaelmora.banter.bosque.03"] = P(
                "Cuidado com as raízes lá em cima. Excelente ponto de emboscada… para nós ou para eles.",
                "Attention aux racines là-haut. Excellent point d'embuscade… pour nous ou pour eux.",
                "Achtet auf die Wurzeln dort oben. Ein idealer Hinterhalt… für uns oder für sie.",
                "小心上面的树根。绝佳的伏击点……对我们如此，对敌人亦然。",
                "انتبهوا للجذور هناك في الأعلى. نقطة كمين ممتازة… لنا أو لهم."),
            ["vaelmora.banter.bosque.04"] = P(
                "Se subirmos primeiro, o problema muda de lado.",
                "Si nous montons les premiers, le problème change de camp.",
                "Wenn wir zuerst hinaufklettern, wechselt das Problem die Seite.",
                "只要我们先上去，麻烦就轮到他们了。",
                "إن صعدنا أولاً، تنتقل المشكلة إلى الجانب الآخر."),
            ["vaelmora.banter.pontes.01"] = P(
                "Uma gota deste vapor já tirou o verniz da minha greva esquerda. Levei três semanas a polir isto.",
                "Une seule goutte de cette vapeur a déjà ôté le vernis de ma grève gauche. J'ai mis trois semaines à la polir.",
                "Ein einziger Tropfen dieses Dampfes hat schon den Glanz von meiner linken Beinschiene gefressen. Drei Wochen habe ich daran poliert.",
                "一滴蒸汽就把我左腿甲的镀层蚀掉了。那可是我抛光了三周的。",
                "قطرة واحدة من هذا البخار أزالت طلاء واقي ساقي الأيسر. استغرقت ثلاثة أسابيع في تلميعه."),
            ["vaelmora.banter.pontes.02"] = P(
                "Relaxa, Valerius. Ácido verde dá um toque moderno. Ninguém usa aço polido nesta estação.",
                "Détends-toi, Valerius. L'acide vert apporte une touche moderne. Personne ne porte d'acier poli cette saison.",
                "Entspann dich, Valerius. Grüne Säure verleiht einen modernen Touch. Polierter Stahl ist diese Saison sowieso out.",
                "放轻松，瓦勒留斯。绿色酸蚀很时髦，这季没人穿亮面钢甲了。",
                "اهدأ يا فاليريوس. الحمض الأخضر يمنحه لمسة عصرية. لا أحد يرتدي الفولاذ المصقول هذا الموسم."),
            ["vaelmora.banter.pontes.03"] = P(
                "Curiosidade mórbida: se alguém cair ali, quanto tempo dura?",
                "Curiosité morbide : si quelqu'un tombe là-dedans, combien de temps tient-il ?",
                "Morbide Neugier: Wenn da jemand reinfällt, wie lange hält er durch?",
                "病态好奇一下：要是有人掉下去，能撑多久？",
                "فضول مريب: إن سقط أحدهم هناك، كم يصمد؟"),
            ["vaelmora.banter.pontes.04"] = P(
                "Menos tempo do que levaste a fazer a pergunta. Continua a andar pelo meio da ponte.",
                "Moins longtemps qu'il ne t'en a fallu pour poser la question. Continue de marcher au milieu du pont.",
                "Kürzer, als du für die Frage gebraucht hast. Bleib in der Mitte der Brücke.",
                "比你问出这句话的时间还短。乖乖走在桥中央。",
                "أقل من الوقت الذي استغرقته لطرح السؤال. واصلي السير في منتصف الجسر."),
            ["vaelmora.banter.ruinas.01"] = P(
                "Olha o tamanho destas colunas… cresci a ouvir histórias de ANU, mas ver pedra verdadeira no chão bate diferente.",
                "Regardez la taille de ces colonnes… j'ai grandi avec les récits d'ANU, mais voir la vraie pierre au sol fait un tout autre effet.",
                "Seht euch die Größe dieser Säulen an… ich bin mit Geschichten über ANU aufgewachsen, aber echten Stein vor sich zu sehen ist etwas ganz anderes.",
                "看看这些石柱的尺寸……我从小听着阿努的传说长大，但亲眼见到倒塌的真石又是另一回事。",
                "انظروا إلى ضخامة هذه الأعمدة… نشأتُ على قصص آنو، لكن رؤية الحجر الحقيقي على الأرض لها وقع مختلف."),
            ["vaelmora.banter.ruinas.02"] = P(
                "A pedra não mente. O que quer que tenha derrubado isto veio de cima — e veio depressa.",
                "La pierre ne ment pas. Quoi que ce soit qui ait abattu ceci est venu d'en haut — et très vite.",
                "Stein lügt nicht. Was auch immer das hier niedergerissen hat, kam von oben — und es kam schnell.",
                "石头不会撒谎。摧毁这里的力量来自天上——而且来势极快。",
                "الحجر لا يكذب. أياً كان ما أسقط هذا فقد جاء من الأعلى — وجاء سريعاً."),
            ["vaelmora.banter.ruinas.03"] = P(
                "Alguém já revirou estes escombros antes de nós. Pegadas de bota pesada, padrão militar… mas sem marcas de combate. Procuravam algo específico.",
                "Quelqu'un a déjà fouillé ces décombres avant nous. Des traces de bottes lourdes, modèle militaire… mais aucune trace de combat. Ils cherchaient quelque chose de précis.",
                "Jemand hat diese Trümmer schon vor uns durchsucht. Schwere Stiefelabdrücke, militärisches Profil… aber keine Kampfspuren. Sie suchten nach etwas Bestimmtem.",
                "有人在我们之前翻过这片废墟。军用重靴的脚印……却没有交战痕迹。他们在找某种特定目标。",
                "لقد فتّش أحدهم هذا الركام قبلنا. آثار أحذية ثقيلة بطراز عسكري… لكن بلا آثار قتال. كانوا يبحثون عن شيء محدد."),
            ["vaelmora.banter.tempo.01"] = P(
                "Pronto, chega de piscar no tempo por dois segundos! O meu estômago ficou no Passado e o meu pequeno-almoço ficou no Presente.",
                "Bon, ça suffit de clignoter dans le temps pendant deux secondes ! Mon estomac est resté dans le Passé et mon petit-déjeuner dans le Présent.",
                "Okay, okay, genug durch die Zeit geblinzelt! Mein Magen ist in der Vergangenheit geblieben und mein Frühstück in der Gegenwart.",
                "行了行了，别在时间里乱闪了！我的胃留在过去，早饭还留在现在呢。",
                "حسناً، كفى وميضاً عبر الزمن! بقيت معدتي في الماضي وبقي فطوري في الحاضر."),
            ["vaelmora.banter.tempo.02"] = P(
                "Aguenta mais um salto e saímos daqui.",
                "Tiens bon pour encore un saut et on sort d'ici.",
                "Noch einen Sprung durchhalten, dann sind wir hier raus.",
                "再撑一次跳跃我们就能离开这里。",
                "اصمدي لقفزة أخرى وسنخرج من هنا."),
            ["vaelmora.banter.tempo.03"] = P(
                "Prefiro enfrentar dez drones do que esta sensação de cair parado.",
                "Je préfère affronter dix drones plutôt que cette sensation de tomber sur place.",
                "Ich stelle mich lieber zehn Drohnen als diesem Gefühl, im Stehen zu fallen.",
                "我宁愿单挑十台无人机，也不想忍受这种原地坠落的感觉。",
                "أفضّل مواجهة عشر طائرات مسيّرة على هذا الشعور بالسقوط وأنا واقف."),
            ["vaelmora.banter.acido.01"] = P(
                "Olha para a minha bota! Estou literalmente a pisar ácido a ferver e está só… morno? Tipo banho de rio?",
                "Regardez ma botte ! Je marche littéralement dans de l'acide bouillant et c'est juste… tiède ? Comme un bain de rivière ?",
                "Seht euch meinen Stiefel an! Ich stehe buchstäblich in kochender Säure und sie ist nur… lauwarm? Wie ein Flussbad?",
                "看我的靴子！我真的踩在沸腾的酸液里，结果只是……温的？像泡河水澡？",
                "انظروا إلى حذائي! أنا أقف حرفياً في حمض يغلي وهو مجرد… دافئ؟ كحمام نهري؟"),
            ["vaelmora.banter.acido.02"] = P(
                "Não confies cegamente em bênção de serpente. Se começar a formigar, desatamos a correr.",
                "Ne fais pas aveuglément confiance à la bénédiction d'un serpent. Si ça commence à picoter, on court.",
                "Vertrau nicht blind auf den Segen einer Schlange. Wenn es zu kribbeln beginnt, rennen wir.",
                "别盲目相信巨蛇的赐福。要是开始发麻，立刻就跑。",
                "لا تثقي ثقة عمياء ببركة أفعى. إن بدأ الوخز نركض فوراً."),
            ["vaelmora.banter.acido.03"] = P(
                "És a alma da festa, sabias?",
                "Tu es vraiment l'âme de la fête, tu sais ?",
                "Du bist echt die Stimmungskanone hier, weißt du das?",
                "你真是派对的气氛担当，知道吗？",
                "أنت روح الحفلة حقاً، أتعلم ذلك؟"),
            ["vaelmora.banter.idle.01"] = P(
                "Estamos a apreciar a paisagem tóxica ou esqueceste-te onde estacionaste a nave?",
                "On admire le paysage toxique ou tu as oublié où tu as garé le vaisseau ?",
                "Bewundern wir die giftige Aussicht oder hast du vergessen, wo das Schiff geparkt ist?",
                "我们是在欣赏剧毒风景，还是你忘了飞船停在哪儿了？",
                "هل نتأمل المنظر السام أم أنك نسيت أين أوقفت السفينة؟"),
            ["vaelmora.banter.idle.02"] = P(
                "Silêncio agradável. Mas as patrulhas inimigas não costumam respeitar pausas para descanso.",
                "Joli silence. Mais les patrouilles ennemies respectent rarement les pauses repos.",
                "Angenehme Stille. Aber feindliche Patrouillen respektieren selten eine Ruhepause.",
                "难得的安静。不过敌方巡逻队通常不会尊重休息时间。",
                "صمت لطيف. لكن دوريات العدو نادراً ما تحترم استراحات الراحة."),
        };

        public static bool TryGet(string key, GameLanguage lang, out string translated)
        {
            translated = null;
            if (string.IsNullOrEmpty(key) || lang == GameLanguage.BR || lang == GameLanguage.EN)
                return false;
            if (ByKey.TryGetValue(key, out var pack))
            {
                translated = pack.Get(lang);
                return !string.IsNullOrEmpty(translated);
            }
            return false;
        }
    }
}
