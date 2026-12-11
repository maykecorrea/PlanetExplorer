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
            ["speaker:Árvore Ancestral"] = P("Árvore Ancestral", "Arbre Ancestral", "Uralter Baum", "远古巨树", "الشجرة القديمة"),
            ["speaker:Gigante Árvore"] = P("Gigante Árvore", "Arbre Géant", "Baumriese", "巨树守护者", "العملاق الشجري"),
            ["speaker:Serpente Cósmica"] = P("Serpente Cósmica", "Serpent Cosmique", "Kosmische Schlange", "宇宙巨蛇", "الأفعى الكونية"),
            ["speaker:Cabeça Esquerda"] = P("Cabeça Esquerda", "Tête Gauche", "Linkes Haupt", "左首", "الرأس الأيسر"),
            ["speaker:Cabeça Central"] = P("Cabeça Central", "Tête Centrale", "Mittleres Haupt", "中首", "الرأس الأوسط"),
            ["speaker:Cabeça Direita"] = P("Cabeça Direita", "Tête Droite", "Rechtes Haupt", "右首", "الرأس الأيمن"),
            ["speaker:Cabeça do Passado"] = P("Cabeça do Passado", "Tête du Passé", "Haupt der Vergangenheit", "过去之首", "رأس الماضي"),
            ["speaker:Cabeça do Presente"] = P("Cabeça do Presente", "Tête du Présent", "Haupt der Gegenwart", "现在之首", "رأس الحاضر"),
            ["speaker:Cabeça do Futuro"] = P("Cabeça do Futuro", "Tête du Futur", "Haupt der Zukunft", "未来之首", "رأس المستقبل"),
            ["speaker:Glob, o Grande Comedor"] = P("Glob, o Grande Comedor", "Glob, le Grand Dévoreur", "Glob, der Große Verschlinger", "大吞噬者格洛布", "غلوب، الملتهم العظيم"),
            ["speaker:Devorador de Crosta"] = P("Devorador de Crosta", "Dévoreur de Croûte", "Krustenverschlinger", "地壳吞噬者", "ملتهم القشرة"),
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
                "Na Clareira de Vidro, a Árvore Ancestral ergue a sua copa cristalina enquanto a seiva antiga pulsa debaixo da terra.",
                "Dans la Clairière de Verre, l'Arbre Ancestral dresse sa cime cristalline tandis que la sève ancienne pulse sous la terre.",
                "Auf der Glaslichtung erhebt der Uralte Baum seine kristalline Krone, während der uralte Saft unter der Erde pulsiert.",
                "在玻璃林间空地上，远古巨树昂起晶莹树冠，古老的树液在地下脉动。",
                "في فسحة الزجاج، ترفع الشجرة القديمة قمتها البلورية بينما تنبض العصارة العتيقة تحت الأرض."),
            ["outro:vaelmora.cena3"] = P(
                "Perante a troca justa e as raízes purificadas sem agressão, a Árvore Ancestral entrega a 1.ª Chave e os seus frutos.",
                "Honorant l'échange juste et les racines purifiées sans violence, l'Arbre Ancestral offre la 1re Clé et ses fruits.",
                "Für den gerechten Tausch und die ohne Gewalt gereinigten Wurzeln überreicht der Uralte Baum den 1. Schlüssel und seine Früchte.",
                "鉴于公平交换与毫无敌意的净化，远古巨树交付了第一把钥匙与它的果实。",
                "تكريماً للتبادل العادل وتطهير الجذور بلا عدوان، تمنح الشجرة القديمة المفتاح الأول وثمارها."),
            ["stage:vaelmora.cena4"] = P(
                "Três cabeças colossais descem da Falésia da Serpente em timbres sobrepostos e sibilantes — Esquerda irónica, Central fria e inquisidora, Direita impaciente e agressiva.",
                "Trois têtes colossales descendent de la Falaise du Serpent en voix sifflantes superposées — Gauche ironique, Centrale froide et inquisitrice, Droite impatiente et agressive.",
                "Drei kolossale Häupter gleiten von der Schlangenklippe herab, mit zischenden, überlagerten Stimmen — Links ironisch, Mitte kühl und forschend, Rechts ungeduldig und aggressiv.",
                "三颗巨首从蛇崖垂落，嘶鸣声交叠回荡——左首冷嘲，中首冷峻审视，右首暴躁逼人。",
                "تنحدر ثلاث رؤوس هائلة من جرف الأفعى بأصوات فحيح متداخلة — الأيسر ساخر، والأوسط بارد ومستجوب، والأيمن نافد الصبر وعدواني."),
            ["outro:vaelmora.cena4"] = P(
                "Aprovado no Tribunal Psicológico — a Serpente reconhece a verdade absoluta no teu pulso.",
                "Approuvé par le Tribunal Psychologique — le Serpent reconnaît la vérité absolue dans votre pouls.",
                "Vom Psychologischen Tribunal anerkannt — die Schlange erkennt die unbedingte Wahrheit in deinem Puls.",
                "通过心理审判——巨蛇从你的脉搏中辨认出了纯粹的真实。",
                "اجتزت المحكمة النفسية — الأفعى تتعرف على الحقيقة المطلقة في نبضك."),
            ["stage:vaelmora.cena5"] = P(
                "Sob a bolha de luz no fundo do Abismo do Glob, uma massa titânica gelatinosa agita-se e ecoa com voz cavernosa e estrondosa.",
                "Sous la bulle de lumière au fond de l'Abysse de Glob, une masse gélatineuse titanesque s'agite et résonne d'une voix caverneuse et tonitruante.",
                "Unter der Lichtblase am Grund von Globs Abgrund regt sich eine titanische Gallertmasse und dröhnt mit höhlenartiger, donnernder Stimme.",
                "在格洛布深渊底部的光泡之下，一团巨型胶质躯体翻涌着，发出轰鸣低沉的回响。",
                "تحت فقاعة الضوء في قاع هاوية غلوب، تتموج كتلة هلامية عملاقة ويدوي صوتها الكهفي الرعدي."),
            ["outro:vaelmora.cena5"] = P(
                "Saciado pelo banquete no Abismo, Glob liberta a 3.ª Chave entre bolhas luminosas.",
                "Rassasié par le festin dans l'Abysse, Glob libère la 3e Clé au milieu de bulles lumineuses.",
                "Gesättigt vom Festmahl im Abgrund gibt Glob den 3. Schlüssel inmitten leuchtender Blasen frei.",
                "享用完深渊盛宴后，格洛布在发光气泡间交出了第三把钥匙。",
                "بعد أن شبع من الوليمة في الهاوية، يحرر غلوب المفتاح الثالث وسط فقاعات مضيئة."),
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

            // ---- Cena 3 — Árvore Ancestral (Roteiro Oficial Unificado) ----
            ["vaelmora.cena3.01"] = P(
                "Antes de abrir a boca, pare. Escute o que está a correr debaixo das suas botas.",
                "Avant d'ouvrir la bouche, arrêtez-vous. Écoutez ce qui court sous vos bottes.",
                "Bevor du den Mund öffnest, halte inne. Höre, was unter deinen Stiefeln fließt.",
                "开口之前，先停下。倾听你靴底之下奔流的声音。",
                "قبل أن تفتح فمك، توقف. استمع لما يجري تحت حذائك."),
            ["vaelmora.cena3.02"] = P(
                "O mundo respira em ciclos... o que sobe cai, o que se parte volta à raiz. E carrega uma centelha antiga demais para mãos tão apressadas.",
                "Le monde respire en cycles... ce qui s'élève retombe, ce qui se brise retourne à la racine. Et vous portez une étincelle bien trop ancienne pour des mains si pressées.",
                "Die Welt atmet in Zyklen... was aufsteigt, fällt; was zerbricht, kehrt zur Wurzel zurück. Und du trägst einen Funken, der viel zu alt ist für so hastige Hände.",
                "世界按循环呼吸……升起者终落，破碎者归根。而你那双急躁的手，承载着太过古老的火花。",
                "العالم يتنفس في دورات... ما يرتفع يسقط، وما ينكسر يعود إلى الجذر. وأنت تحمل شرارة أقدم بكثير من أن تمسكها أيدٍ متعجلة."),
            ["vaelmora.cena3.03"] = P(
                "Toda a energia tomada exige retorno. Se veio apenas arrancar o que brilha, erga a sua lâmina e prove que suporta o peso da terra. Se veio compreender, curve-se e escute.",
                "Toute énergie prise exige un retour. Si vous êtes venu arracher ce qui brille, levez votre lame et prouvez que vous supportez le poids de la terre. Si vous êtes venu comprendre, inclinez-vous et écoutez.",
                "Jede genommene Energie verlangt Ausgleich. Wenn du nur gekommen bist, um herauszureißen, was glänzt, erhebe deine Klinge und beweise, dass du das Gewicht der Erde trägst. Wenn du verstehen willst, verneige dich und höre zu.",
                "凡取走的能量必有偿还。若你只为掠夺光芒而来，便举起利刃，证明你能承受大地之重；若你为理解而来，便俯身倾听。",
                "كل طاقة تُؤخذ تتطلب مقابلاً. إن جئت فقط لانتزاع ما يلمع، فارفع نصلك وأثبت أنك تتحمل ثقل الأرض. وإن جئت لتفهم، فانحنِ واستمع."),
            ["vaelmora.cena3.04"] = P(
                "Poucos ainda sabem ouvir antes de cortar. Leve a primeira chave... e leve os meus frutos. Mais adiante, uma fome antiga vai testar se prefere alimentar ou destruir.",
                "Peu savent encore écouter avant de trancher. Prenez la première clé... et prenez mes fruits. Plus loin, une faim ancienne testera si vous préférez nourrir ou détruire.",
                "Nur wenige verstehen es noch, vor dem Schneiden zuzuhören. Nimm den ersten Schlüssel... und nimm meine Früchte. Weiter vorn wird ein uralter Hunger prüfen, ob du lieber nährst oder zerstörst.",
                "如今鲜有人懂得先倾听再挥刃。带走第一把钥匙……也带走我的果实。前方有一股古老的饥饿，将考验你愿喂养还是毁灭。",
                "قليلون ما زالوا يعرفون كيف يصغون قبل القطع. خذ المفتاح الأول... وخذ ثماري. أمامك جوع قديم سيختبر إن كنت تفضل الإطعام أم التدمير."),
            ["vaelmora.cena3.05"] = P(
                "Então é aço que oferece à raiz. Que a clareira cobre o preço da sua pressa.",
                "C'est donc l'acier que vous offrez à la racine. Que la clairière exige le prix de votre hâte.",
                "Also bietest du der Wurzel Stahl. Möge die Lichtung den Preis deiner Hast einfordern.",
                "原来你献给根须的是钢铁。那就让林间空地讨回你急躁的代价吧。",
                "إذن الفولاذ هو ما تقدمه للجذر. فلتأخذ الفسحة ثمن عجلتك."),
            ["vaelmora.cena3.06"] = P(
                "A terra lembra cada passo arrogante!",
                "La terre se souvient de chaque pas arrogant !",
                "Die Erde erinnert sich an jeden hochmütigen Schritt!",
                "大地铭记着每一个傲慢的脚步！",
                "الأرض تتذكر كل خطوة متغطرسة!"),
            ["vaelmora.cena3.07"] = P(
                "Cortou o galho... mas não a raiz. Tome a chave. O tempo à frente não será tão paciente quanto eu.",
                "Vous avez tranché la branche... mais pas la racine. Prenez la clé. Le temps devant vous ne sera pas aussi patient que moi.",
                "Du hast den Ast abgeschlagen... aber nicht die Wurzel. Nimm den Schlüssel. Die Zeit vor dir wird nicht so geduldig sein wie ich.",
                "你斩断了枝干……却未断根须。拿走钥匙吧。前方的时光不会像我这般耐心。",
                "لقد قطعت الغصن... لا الجذر. خذ المفتاح. الزمن القادم لن يكون صبوراً مثلي."),

            // ---- Cena 4 — Serpente Cósmica (Roteiro Oficial Unificado) ----
            ["vaelmora.cena4.01"] = P(
                "Olhem só o que se arrastou até à minha pedra. Três mortais… e cheiro insuportável de mentira bem ensaiada.",
                "Regardez donc ce qui a rampé jusqu'à ma pierre. Trois mortels… et une odeur insupportable de mensonge bien répété.",
                "Seht nur, was auf meinen Felsen gekrochen ist. Drei Sterbliche… und ein unerträglicher Gestank wohl einstudierter Lügen.",
                "瞧瞧是什么爬上了我的巨石。三个凡人……还有令人作呕的精心排练的谎言气味。",
                "انظروا ما الذي زحف إلى صخرتي. ثلاثة فانون… ورائحة لا تُطاق لكذبة مُتقنة التدريب."),
            ["vaelmora.cena4.02"] = P(
                "Antes de tocar na minha chave, responda sem enfeite.",
                "Avant de toucher à ma clé, répondez sans détour.",
                "Bevor du meinen Schlüssel berührst, antworte ohne Beschönigung.",
                "在触碰我的钥匙之前，如实作答，休要修饰。",
                "قبل أن تلمس مفتاحي، أجب بلا تجميل."),
            ["vaelmora.cena4.03"] = P(
                "Diga o que realmente o trouxe até Vael-Mora — dever... ou medo do que deixou para trás?",
                "Dites ce qui vous a vraiment amené sur Vael-Mora — le devoir... ou la peur de ce que vous avez laissé derrière vous ?",
                "Sag, was dich wirklich nach Vael-Mora geführt hat — Pflicht... oder Angst vor dem, was du zurückgelassen hast?",
                "说出真正带你来到瓦埃尔-莫拉的原因——是职责……还是对身后遗留之物的恐惧？",
                "قل ما الذي أتى بك حقاً إلى فايل-مورا — الواجب... أم الخوف مما تركته خلفك؟"),
            ["vaelmora.cena4.04"] = P(
                "Minta uma única sílaba e o ácido dissolve até o seu nome.",
                "Mentez d'une seule syllabe et l'acide dissoudra jusqu'à votre nom.",
                "Lüge eine einzige Silbe, und die Säure löst selbst deinen Namen auf.",
                "哪怕撒谎一个音节，酸液连你的名字都会一并融化。",
                "اكذب بمقطع واحد فقط وسيذيب الحمض حتى اسمك."),
            ["vaelmora.cena4.05"] = P(
                "Raro... o pulso não vacilou.",
                "Rare... le pouls n'a pas vacillé.",
                "Selten... der Puls hat nicht gezuckt.",
                "难得……脉搏丝毫未乱。",
                "نادر... لم يضطرب النبض."),
            ["vaelmora.cena4.06"] = P(
                "Honestidade crua tem um gosto amargo, mas limpo.",
                "L'honnêteté brute a un goût amer, mais pur.",
                "Rohe Ehrlichkeit schmeckt bitter, aber rein.",
                "赤裸的诚实滋味苦涩，却很纯粹。",
                "للصدق العاري طعم مرّ، لكنه نقي."),
            ["vaelmora.cena4.07"] = P(
                "Leve a chave, a proteção contra o meu ácido e uma gota do meu veneno. O glutão do abismo reconhecerá o sabor.",
                "Prenez la clé, la protection contre mon acide et une goutte de mon venin. Le glouton de l'abysse en reconnaîtra la saveur.",
                "Nimm den Schlüssel, den Schutz vor meiner Säure und einen Tropfen meines Gifts. Der Vielfraß des Abgrunds wird den Geschmack erkennen.",
                "拿走钥匙、抵御我酸液的庇护，以及一滴我的毒液。深渊里的饕餮会认出这股味道。",
                "خذ المفتاح والحماية من حمضي وقطرة من سمّي. سيتعرف نَهِم الهاوية على المذاق."),
            ["vaelmora.cena4.08"] = P(
                "MENTIRA! Eu senti o cheiro antes de respirar!",
                "MENSONGE ! J'en ai senti l'odeur avant même que vous ne respiriez !",
                "LÜGE! Ich habe es gerochen, noch bevor du geatmet hast!",
                "谎言！你还没开口吸气我就闻到了！",
                "كذب! لقد شممت الرائحة قبل أن تتنفس!"),
            ["vaelmora.cena4.09"] = P(
                "Julgamento encerrado. Que o ácido mostre o que sobra de si sem disfarce.",
                "Jugement clos. Que l'acide révèle ce qu'il reste de vous sans masque.",
                "Urteil geschlossen. Möge die Säure zeigen, was ohne Maske von dir übrig bleibt.",
                "审判终结。让酸液照出你卸下伪装后还剩什么吧。",
                "انتهى الحكم. ليكشف الحمض ما يتبقى منك بلا قناع."),
            ["vaelmora.cena4.10"] = P(
                "Para onde olha agora? Três olhos, nenhuma saída!",
                "Où regardez-vous maintenant ? Trois yeux, aucune issue !",
                "Wohin blickst du jetzt? Drei Augen, kein Ausweg!",
                "你现在要往哪看？三双蛇眼，无处可逃！",
                "إلى أين تنظر الآن؟ ثلاث عيون، ولا مخرج!"),
            ["vaelmora.cena4.11"] = P(
                "Forte o bastante para sobreviver à própria mentira... Leve a chave e o veneno. Vael vai enxergar o que tentou esconder de nós.",
                "Assez fort pour survivre à votre propre mensonge... Prenez la clé et le venin. Vael verra ce que vous avez tenté de nous cacher.",
                "Stark genug, um die eigene Lüge zu überleben... Nimm den Schlüssel und das Gift. Vael wird sehen, was du vor uns zu verbergen versuchtest.",
                "足以从自己的谎言中活下来……拿走钥匙和毒液吧。瓦埃尔会看穿你试图隐瞒我们的一切。",
                "قوي بما يكفي لتنجو من كذبتك... خذ المفتاح والسم. سيرى فايل ما حاولت إخفاءه عنا."),

            // ---- Cena 5 — Glob, o Grande Comedor (Roteiro Oficial Unificado) ----
            ["vaelmora.cena5.01"] = P(
                "QUEM?! QUEM ESTÁ A PISAR NO MEU FUNDO?!",
                "QUI ?! QUI PIÉTINE MON FOND ?!",
                "WER?! WER TRAMPELT AUF MEINEM GRUND HERUM?!",
                "谁？！是谁在踩我的深渊底盘？！",
                "من؟! من الذي يدوس قاعي؟!"),
            ["vaelmora.cena5.02"] = P(
                "Pequeno... magro... não dá nem para um gole! Quer a chave que brilha no meu bucho? Então pague o banquete! Traga os frutos doces da Árvore e o veneno quente da Serpente — ou vire o prato principal!",
                "Petit... maigre... même pas de quoi faire une gorgée ! Vous voulez la clé qui brille dans ma panse ? Alors payez le festin ! Apportez les fruits sucrés de l'Arbre et le venin brûlant du Serpent — ou devenez le plat principal !",
                "Klein... mager... reicht nicht mal für einen Schluck! Willst du den Schlüssel, der in meinem Bauch glänzt? Dann bezahle das Festmahl! Bring die süßen Früchte des Baums und das heiße Gift der Schlange — oder werde zum Hauptgang!",
                "又小……又瘦……连塞牙缝都不够！想要我肚子里发光的钥匙？那就端上盛宴！把巨树的甜果和巨蛇的烈毒带来——否则你就当主菜！",
                "صغير... نحيل... لا يكفي حتى لجرعة واحدة! أتريد المفتاح اللامع في بطني؟ إذن ادفع ثمن الوليمة! أحضر ثمار الشجرة الحلوة وسم الأفعى الحار — وإلا صرت الطبق الرئيسي!"),
            ["vaelmora.cena5.03"] = P(
                "Haaaah... doce da raiz... e o ardor da cobra! Isto sim acorda o abismo! Pegue a sua maldita chave antes que eu mude de ideias... e suma da minha mesa!",
                "Haaaah... la douceur de la racine... et la brûlure du serpent ! Voilà qui réveille l'abysse ! Prenez votre fichue clé avant que je change d'avis... et disparaissez de ma table !",
                "Haaaah... die Süße der Wurzel... und die Glut der Schlange! Das weckt den Abgrund! Nimm deinen verdammten Schlüssel, bevor ich es mir anders überlege... und verschwinde von meinem Tisch!",
                "哈啊……树根的甘甜……配上毒蛇的辛辣！这才叫唤醒深渊！趁我反悔前拿走你的破钥匙……从我的餐桌上滚蛋！",
                "هااااه... حلاوة الجذر... وحرقة الأفعى! هذا حقاً يوقظ الهاوية! خذ مفتاحك اللعين قبل أن أغير رأيي... واغرب عن مائدتي!"),
            ["vaelmora.cena5.04"] = P(
                "VEIO DE MÃOS VAZIAS E OLHO GRANDE?! ENTÃO OLHE PARA CIMA! EU VOU CRESCER ATÉ ENGOLIR ESTE ABISMO INTEIRO CONSIGO LÁ DENTRO!",
                "VENU LES MAINS VIDES ET L'ŒIL AVIDE ?! ALORS REGARDEZ EN HAUT ! JE VAIS GRANDIR JUSQU'À AVALER TOUT CET ABYSSE AVEC VOUS DEDANS !",
                "MIT LEEREN HÄNDEN UND GIERIGEN AUGEN GEKOMMEN?! DANN BLICK NACH OBEN! ICH WERDE WACHSEN, BIS ICH DIESEN GANZEN ABGRUND SAMT DIR VERSCHLINGE!",
                "两手空空还贪心不足？！那就抬头看吧！我要膨胀到把整片深渊连同你一起吞下去！",
                "أجئت فارغ اليدين وبعينين جشعتين؟! إذن انظر إلى الأعلى! سأكبر حتى أبتلع هذه الهاوية كلها وأنت بداخلها!"),
            ["vaelmora.cena5.05"] = P(
                "NÃO CORRA, PETISCO! VAI VIRAR POEIRA NO MEU CHÃO!",
                "NE COURS PAS, AMUSE-BOUCHE ! TU VAS FINIR EN POUSSIÈRE SUR MON SOL !",
                "RENN NICHT WEG, HAPPEN! DU WIRST ZU STAUB AUF MEINEM BODEN!",
                "别跑，小点心！在我地盘上把你砸成粉末！",
                "لا تهرب يا وجبة خفيفة! ستتحول إلى غبار على أرضي!"),
            ["vaelmora.cena5.06"] = P(
                "AINDA DE PÉ?! EU NÃO MASTIGO DUAS VEZES!",
                "ENCORE DEBOUT ?! JE NE MÂCHE PAS DEUX FOIS !",
                "NOCH AUF DEN BEINEN?! ICH KAUE NICHT ZWEIMAL!",
                "还站得住？！我可不嚼第二遍！",
                "ما زلت واقفاً؟! أنا لا أمضغ مرتين!"),
            ["vaelmora.cena5.07"] = P(
                "Argh... finalmente... o estômago... calou... Pegue a chave... devorador...",
                "Argh... enfin... l'estomac... s'est tu... Prenez la clé... dévoreur...",
                "Argh... endlich... der Magen... schweigt... Nimm den Schlüssel... Verschlinger...",
                "呃啊……终于……肚子……安静了……拿走钥匙吧……吞噬者……",
                "آرغ... أخيراً... هدأت... المعدة... خذ المفتاح... أيها الملتهم..."),
            ["vaelmora.vael.derrota"] = P(
                "Enfim, poderei seguir no tempo... Estava preso há eons... Adeus...",
                "Enfin, je pourrai avancer dans le temps... J'étais prisonnier depuis des éons... Adieu...",
                "Endlich darf ich in der Zeit weiterziehen... Ich war Äonen gefangen... Lebt wohl...",
                "终于，我能随时间前行了……我已被囚禁了无数纪元……永别了……",
                "أخيراً سأتمكن من المضي في الزمن... كنت سجيناً لدهور... وداعاً..."),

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
