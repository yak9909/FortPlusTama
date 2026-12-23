# 玉の一覧から、性能表・アイテムのクラス・日本語の表示名を作る。威力は Terraria 向けに決めた値、ほかは原作の値。
# 使い方: build_data.py <analysis> <MOD>
import sys,re,glob,os
A,M=sys.argv[1:3]
D=[ # 番号, クラス, 威力, ノックバック
(1,'Yumi',8,2),
(2,'Gun',5,1),
(3,'Ken',4,4),
(4,'Tate',1,0),
(5,'Baku',18,5),
(6,'Ma',9,0),
(7,'Dokyu',10,3),
(8,'Yari',6,3),
(9,'Hou',24,6),
(10,'Nagi',7,4),
(11,'Hane',22,2),
(12,'Retsu',14,2),
(13,'San',6,3),
(14,'Nerai',150,6),
(15,'Uki',38,5),
(16,'Michibiki',110,5),
(17,'Tsukuroi',1,0),
(18,'Iyashi',1,0),
(19,'Kabe',1,0),
(20,'Tobi',45,4),
(21,'Sen',90,5),
(22,'Ki',34,1),
(23,'Hen',30,3),
(24,'Kai',70,1),
(31,'Hone',5,3),
(32,'Geki',28,6),
(33,'Dan',24,6),
(34,'Sei',1,0),
(35,'Nin',28,2),
(36,'Syou',20,2),
(37,'Hana',7,2),
(38,'Han',30,4),
(39,'Push',14,10),
(40,'Gei',1,0),
(41,'Nie',1,0),
(42,'Mato',1,0),
(43,'Tui',55,5),
(44,'Hako',15,2),
(45,'Yami',80,3),
(46,'Senkai',36,2),
(47,'Sai',1,0),
(48,'Ki48',18,5),
(49,'Kaku',900,10),
(50,'Sya',170,7),
(51,'Hoshi',130,2),
(52,'Kon',75,4),
(53,'Kan',130,3),
(54,'Sa',95,3),
(25,'WoodWall',1,0),
(26,'StoneWall',1,0),
(27,'PaperWall',1,0),
(28,'IronWall',1,0),
(57,'SwingWide',1,0),
(58,'SwingNarrow',1,0),
(59,'TargetWall',1,0),
(60,'Elevator',1,0),
]
# 壁の表示名は、原作の説明カードにある名前
WALL={25:'木の要塞壁',26:'石の要塞壁',27:'紙の要塞壁',28:'鉄の要塞壁',57:'スイング要塞壁（広）',58:'スイング要塞壁（狭）',59:'ターゲッティング要塞壁',60:'エレベータ要塞壁'}
main=open(A+'/export/script/scripts/FORT_P_fla/MainTimeline.as',encoding='utf-8-sig').read()
U={int(a):(int(b),int(c),d) for a,b,c,d in re.findall(r'unit_data\[(\d+)\] = \{\s*"TAB":\d+,\s*"COST":(\d+),\s*"TECH":(\d+),\s*"NM":"(.+?)"',main)}
assert len(D)==56
# 説明は help.txt（原作の文）。文ごとに改行する
HELP={int(m[1]):m[2].strip().replace('/','') for m in re.finditer(r'^(\d+)[=*](.+)$',open(os.path.dirname(os.path.abspath(__file__))+'/help.txt',encoding='utf-8').read(),re.M)}
cs=['// analysis/tools/build_data.py が生成。手で編集しない。','using System.Collections.Generic;','namespace FortPlusTama;','',
'/// <summary>玉の性能。HP・攻撃間隔（原作コマ）・価格・技術レベルは原作の値。</summary>',
'public record TamaData(int Id, int Hp, int Speed, int Cost, int Tech, int Damage, float Knockback)','{','    static readonly Dictionary<int, TamaData> all = new()','    {']
items=[];it=['	Items: {','		DesignItem: {','			DisplayName: 要塞デザイン','			Tooltip:',"				'''",'				守備隊員や要塞壁を選ぶメニューを開きます。','				左クリックで、選んだ守備隊員を配置します。','				続けて、向けたい方向をもう一度左クリックすると、向きが決まります。','				Shiftを押している間は、45度刻みになります。右クリックなら、配置をやめます。','				配置した守備隊員を左クリックすると、向きを決め直せます。','				右クリックで、メニューを開閉します。配置した守備隊員の上なら、片付けます。','				Ctrlを押しながら配置した物を掴むと、コピーして、離した所に配置します。','				メニューは、ボタンのない所を掴むと動かせます。',"				'''",'		}',''];pj=['	Projectiles: {']
for i,c,d,k in D:
    src=open(glob.glob(f'{A}/export/script/scripts/UNIT{i:02}_*.as')[0],encoding='utf-8-sig').read()
    if i in WALL: # 壁は、ひび割れの5段階それぞれに maxhp の耐久がある。紙だけは一撃
        m=re.search(r'var maxhp:int = (\d+)',src); hp=int(m[1])*5 if m else 1; sp=0; cost,tech,_=U[i]; nm=WALL[i]
    else:
        hp=int(re.search(r'var max_hp:int = (\d+)',src)[1]);sp=int(re.search(r'var speed:int = (\d+)',src)[1]); cost,tech,nm=U[i]
    cs.append(f'        [{i}] = new({i}, {hp}, {sp}, {cost}, {tech}, {d}, {k}), // {nm}')
    items.append(f'public class {c}Item : TamaItem<{c}> {{ }}')
    tip=[x+'。' for x in HELP[i].split('。') if x]+[f'HP: {hp}']
    it+= [f'		{c}Item: {{',f'			DisplayName: {nm}',"			Tooltip:","				'''"]+['				'+x for x in tip]+["				'''",'		}','']
    pj.append(f'		{c}.DisplayName: {nm}')
order=re.search(r'unit_edit_no = \[([^\]]*)\]',main)[1].split(',')[1:49]+'25 26 27 28 0 0 58 57 59 60 0 0'.split() # 9と10のタブ。使わない壁は詰め、空きは 0
assert sorted(int(x) for x in order if x!='0')==sorted(x[0] for x in D)
cs+=['    };','','    public static TamaData Get(int id) => all[id];','','    /// <summary>原作の編集画面での並び。6つずつで1つのタブ。0 は空き。</summary>','    public static readonly int[] Order = { '+', '.join(order)+' };','','    /// <summary>空きを除いた全種類。</summary>','    public static readonly int[] All = System.Array.FindAll(Order, i => i > 0);','','    /// <summary>要塞壁の番号か（25〜30、55〜60）。</summary>','    public static bool IsWall(int id) => id is >= 25 and <= 30 or >= 55;','}','']+items+['']
open(M+'/TamaData.cs','w',encoding='utf-8',newline='\n').write('\n'.join(cs))
names=dict(Explosion='爆発',Melee='斬撃',HealZone='回復',Arrow='矢',HeavyArrow='太矢',Bullet='銃弾',MinigunBullet='機銃弾',Pellet='散弾',Bolt='雷',Bomb='爆弾',PlaneBomb='投下爆弾',CannonBall='砲弾',TankShell='戦車砲弾',Bouncer='跳弾',Splitter='分裂弾',BigBall='大玉',Shuriken='手裏剣',Piercer='光の刃',PushWave='音波',Firework='花火',Spark='火の粉',Reflected='打ち返した弾',Bazooka='ロケット弾',HomingMissile='誘導ミサイル',TruckMissile='ミサイル',ContainerMissile='小型ミサイル',Container='コンテナ',Nuke='核ミサイル',MagicBeam='ビーム',StarAim='照準',StarBeam='衛星砲',SearchLaser='追尾レーザー',Kekkai='結界',Plane='飛行機',Heli='ヘリコプター',Tank='戦車',Truck='ミサイル車両',Kaminari='カミナリ',Katai='カタイ',Togatta='トガッタ',Yowai='ヨワイ',FloatingBarrier='障壁',Box='箱',StarShield='星の盾',HolyCross='復活の光',Floater='機雷',HoneServant='骨玉')
pj+=[f'		{a}.DisplayName: {b}' for a,b in names.items()]
cf='''	Configs: {
		TamaConfig: {
			DisplayName: サーバー設定

			Headers: {
				Slots: 枠
				Nie: 贄玉
				Unlock: 玉の解禁
				Battle: 戦い
			}

			BallSlots: {
				Label: 玉1体に必要なSentry枠
				Tooltip: 0.1なら、1枠につき10体まで置けます。0なら、枠を使いません
			}

			WallSlots: {
				Label: 要塞壁1個に必要なSentry枠
				Tooltip: 0.05なら、1枠につき20個まで置けます。0なら、枠を使いません
			}

			NieDebuffOn: {
				Label: 贄玉が倒された後のデバフ
				Tooltip: オンにすると、倒された贄玉がしばらくSentry枠を取り続けます
			}

			NieMinutes: {
				Label: 贄玉のデバフの長さ（分）
				Tooltip: 次に倒された贄玉から変わります
			}

			NieSlots: {
				Label: 倒された贄玉1体が取り続ける枠
				Tooltip: 0なら、デバフは付きません
			}

			UnlockByBoss: {
				Label: ボスを倒すと玉が解禁される
				Tooltip: オンにすると、まだ倒していないボスを倒すたびに、原作の順番で玉が解禁されます。オフにすると、すべての玉を最初から使えます
			}

			StagesPerBoss: {
				Label: ボス1体で進む解禁の段階
				Tooltip: 原作の解禁は全部で15段階です。大きくするほど早く解禁されます
			}

			StartStage: {
				Label: 最初から解禁されている段階
				Tooltip: 0なら、原作で最初から使える玉だけです
			}

			BallsTakeDamage: {
				Label: 玉と要塞壁がダメージを受ける
				Tooltip: オンにすると、玉や要塞壁が敵や敵弾に触れたときにHPが減り、0になると倒されます
			}

			DamageMultiplier: {
				Label: 玉の威力の倍率
				Tooltip: ""
			}
		}

		TamaClientConfig: {
			DisplayName: クライアント設定

			Headers.Sound: 音

			Volume: {
				Label: 効果音の音量
				Tooltip: ""
			}
		}
	}

	Common: {
		SlotCost: Sentry枠を{0}使います。（1枠につき{1}体まで）
		SlotFree: Sentry枠を使いません。（何体でも置けます）
		Aim: 左クリックで配置し、もう一度左クリックで向きを決めます。
		Copy: Ctrlを押しながら配置した物を掴むと、コピーできます。
		NieCost: やられると{0}分間、Sentry枠を{1}取り続けます。
		NeedUnlock: ボスを倒して玉を解禁する
		NeedBoss: "使用制限中です。まだ倒していないボスを、あと{0}体倒すと使用できます。"
		Unlocked: "使用できる守備隊員が増えました。 {0}"
		Recall: 右クリックで、この種類の守備隊員をすべて片付けます。
		EvilBar: 邪悪なインゴット
	}'''
open(M+'/Localization/en-US.hjson','w',encoding='utf-8',newline='\n').write('Mods: {\n	FortPlusTama: {\n'+'\n'.join('	'+l if l else '' for l in '\n'.join(it+['	}','']+pj+['	}','','	Buffs: {','		NieDebuff: {','			DisplayName: 贄の代償','			Description: やられた贄玉が、Sentry枠を{0}取り続けています。かわいそう・・・。','		}','	}','']+cf.split('\n')).split('\n'))+'\n	}\n}\n')
