using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text;
using System.Drawing;
using System.Windows.Forms;
using System.Diagnostics;
using System.Text.RegularExpressions;

class Save {
 public byte[] bytes;
 public bool hard;
 public Dictionary<string,int> vals=new Dictionary<string,int>();
 public Dictionary<string,int> offsets=new Dictionary<string,int>();
 public Dictionary<string,int> ends=new Dictionary<string,int>();
 public List<int> drinks=new List<int>();
 public static string[] fields="Coins LP AlcoholMax PersistentAlcoholMaxBonus InitialActiveTrickCount PlayerLevel TotalXP GameLevel LevelWinCount ClearRoundIndex OneNightCount PlayerAlcohol RemainingSearchCount MaxSearchCount".Split();
 public static string[] titles="金币 剩余生命数量 酒量上限 初始诡计数 玩家等级 总经验 游戏等级 胜利次数 通关轮次索引 OneNight计数 探索·当前酒量 探索·剩余次数 探索·上限".Split();
 public const string soul="AcquiredSoulCounts", drink="UnlockedDrinkIDs", rank="SkillItemRanks";
 public static void Check(bool ok,string msg=null){if(!ok)throw new InvalidDataException(msg??Lang.T("不支持的存档结构或数据已损坏","Unsupported or damaged save file."));}
 int I(int p){return BitConverter.ToInt32(bytes,p);}
 string S(ref int p){
 int n=I(p);p+=4;Check(n>0&&n<1024&&p+n<=bytes.Length&&bytes[p+n-1]==0);
 string s=Encoding.ASCII.GetString(bytes,p,n-1);p+=n;return s;
 }
 string Type(ref int p,int level=0){
 Check(level<8);string t=S(ref p);int n=I(p);p+=4;Check(n>=0&&n<8);
 for(int i=0;i<n;i++)t+="/"+Type(ref p,level+1);return t;
 }
 public Save(byte[] data){
 bytes=data;Check(bytes.Length>60&&Encoding.ASCII.GetString(bytes,0,4)=="GVAS"&&I(4)==3);
 int p=26;S(ref p);Check(I(p)==3&&I(p+4)>=0&&I(p+4)<5000);p+=8+20*I(p+4);
 Check(S(ref p)=="/Script/Bacchus.BCS_SaveGame",Lang.T("请选择本游戏的 GameData.sav","Select the game's GameData.sav file."));
 Check(bytes[p++]==0);Parse(ref p,bytes.Length-4,false);Check(p==bytes.Length-4&&I(p)==0);
 Check(vals.ContainsKey("SaveDataVersion")&&vals["SaveDataVersion"]==19,Lang.T("仅支持已验证的存档版本 19","Only save format version 19 is supported."));
 Check(vals.ContainsKey("Coins"));
 }
 void Parse(ref int p,int limit,bool nested){
 while(p<limit){
 string k=S(ref p);if(k=="None"){Check(p==limit);return;}
 string t=Type(ref p);int size=I(p);p+=4;byte flags=bytes[p++];Check(size>=0&&size<=limit-p&&(flags&~56)==0);
 int end=p+size;
 if(!nested&&k=="Difficulty"&&t.StartsWith("EnumProperty/"))hard=Encoding.ASCII.GetString(bytes,p,size).Contains("EBCS_Difficulty::Hard");
 else if(!nested&&k=="SearchState"&&t.StartsWith("StructProperty/BCS_SearchSaveState/"))Parse(ref p,end,true);
 else if(t=="IntProperty"&&(fields.Contains(k)||k=="SaveDataVersion")){
 Check(size==4);offsets.Add(k,p);vals.Add(k,I(p));
 }else if(!nested&&(k==drink||k==soul||k==rank||k=="CurrentSkillItemIDs")){
 offsets.Add(k,p);ends.Add(k,end);
 bool map=k==soul||k==rank;
 if(map){Check(t==(k==soul?"MapProperty/NameProperty/IntProperty":"MapProperty/IntProperty/IntProperty")&&I(p)==0);p+=4;}
 else Check(t=="ArrayProperty/IntProperty");
 int n=I(p);p+=4;Check(n>=0&&n<=10000);
 for(int i=0;i<n;i++){
 if(k==drink)drinks.Add(I(p));
 else{
 string id="slot"+i;
 if(k==soul){id=S(ref p);Check(Regex.IsMatch(id,@"^SOULS_[A-Z0-9_]+$"));}
 if(k==rank){id="rank"+I(p);p+=4;}
 vals.Add(id,I(p));offsets.Add(id,p);
 }
 p+=4;
 }
 Check(p==end);
 }
 p=end;
 }
 throw new InvalidDataException(Lang.T("缺少存档结束标记","Missing end marker in the save file."));
 }
 // UE5 can omit fields whose values match class defaults. Insert only explicitly edited integers.
 public Save Patch(Dictionary<string,int> edits){
     int lives;
     if(edits.TryGetValue("LP",out lives))Check(lives>=0&&lives<=3,Lang.T("剩余生命数量范围为 0–3。","Lives must be between 0 and 3."));
     // A new save may have no rank map at all. Omit locked entries instead of persisting a zero key.
     var changes=edits.Where(x=>x.Key.StartsWith("rank")).ToList();
     if(changes.Count>0){
         var scalar=edits.Where(x=>!x.Key.StartsWith("rank")).ToDictionary(x=>x.Key,x=>x.Value);
         Save state=scalar.Count==0?this:Patch(scalar);
         var map=state.vals.Where(x=>x.Key.StartsWith("rank")).ToDictionary(x=>int.Parse(x.Key.Substring(4)),x=>x.Value);
         foreach(var kv in changes){
             int id=int.Parse(kv.Key.Substring(4));Check(kv.Value>=0&&kv.Value<=3);
             if(kv.Value==0)map.Remove(id);else map[id]=kv.Value;
         }
         return state.WithRanks(map);
     }
     byte[] result=(byte[])bytes.Clone();
     foreach(var pair in edits.Where(x=>offsets.ContainsKey(x.Key)))
         BitConverter.GetBytes(pair.Value).CopyTo(result,offsets[pair.Key]);
     using(var stream=new MemoryStream())using(var w=new BinaryWriter(stream)){
         Action<string> name=x=>{w.Write(x.Length+1);w.Write(Encoding.ASCII.GetBytes(x));w.Write((byte)0);};
         foreach(var pair in edits.Where(x=>!offsets.ContainsKey(x.Key))){
             Check(new[]{"PlayerLevel","TotalXP","PersistentAlcoholMaxBonus","AlcoholMax","GameLevel","LevelWinCount","LP"}.Contains(pair.Key));
             name(pair.Key);name("IntProperty");w.Write(0);w.Write(4);w.Write((byte)0);w.Write(pair.Value);
         }
         if(stream.Length>0){
             int end=result.Length-13;
             Check(end>0&&I(end)==5&&Encoding.ASCII.GetString(result,end+4,5)=="None\0");
             result=result.Take(end).Concat(stream.ToArray()).Concat(result.Skip(end)).ToArray();
         }
     }
     var updated=new Save(result);
     Check(edits.All(x=>updated.vals[x.Key]==x.Value)&&vals.All(x=>edits.ContainsKey(x.Key)||updated.vals[x.Key]==x.Value));
     return updated;
 }
 Save WithRanks(Dictionary<int,int> map){
     using(var stream=new MemoryStream())using(var w=new BinaryWriter(stream)){
         Action<string> name=x=>{w.Write(x.Length+1);w.Write(Encoding.ASCII.GetBytes(x));w.Write((byte)0);};
         var src=bytes;
         int start=src.Length-13,end=start;
         if(offsets.ContainsKey(rank)){
             start=offsets[rank]-5;end=ends[rank];
         }else{
             Check(I(start)==5&&Encoding.ASCII.GetString(src,start+4,5)=="None\0");
             name(rank);name("MapProperty");w.Write(2);
             for(int i=0;i<2;i++){name("IntProperty");w.Write(0);}
         }
         w.Write(8+map.Count*8);w.Write(offsets.ContainsKey(rank)?src[start+4]:(byte)0);
         w.Write(0);w.Write(map.Count);
         foreach(var item in map.OrderBy(x=>x.Key)){w.Write(item.Key);w.Write(item.Value);}
         var save=new Save(src.Take(start).Concat(stream.ToArray()).Concat(src.Skip(end)).ToArray());
         Check(map.All(x=>save.vals["rank"+x.Key]==x.Value)&&save.vals.Keys.Count(x=>x.StartsWith("rank"))==map.Count);
         Check(vals.Where(x=>!x.Key.StartsWith("rank")).All(x=>save.vals[x.Key]==x.Value));
         return save;
     }
 }
 // Unlocking a special card and increasing its rank are separate save operations.
 public Save WithDrinks(List<int> ids){
     Check(offsets.ContainsKey(drink),Lang.T("这份存档缺少酒类列表，无法修改特殊卡解锁状态。","No drink list found. Special card unlocks cannot be changed."));
     int start=offsets[drink]-5;
     using(var stream=new MemoryStream())using(var w=new BinaryWriter(stream)){
         w.Write(4+4*ids.Count);w.Write(bytes[start+4]);w.Write(ids.Count);
         foreach(int id in ids)w.Write(id);
         var next=new Save(bytes.Take(start).Concat(stream.ToArray()).Concat(bytes.Skip(ends[drink])).ToArray());
         Check(next.drinks.SequenceEqual(ids)&&next.vals.Count==vals.Count&&vals.All(x=>next.vals[x.Key]==x.Value));
         return next;
     }
 }
 public int[] Hand(){
     return vals.Where(x=>x.Key.StartsWith("slot")).OrderBy(x=>int.Parse(x.Key.Substring(4))).Select(x=>x.Value).ToArray();
 }
 public static void Replace(string file,byte[] before,byte[] after,string backup){
 new Save(after);Check(File.ReadAllBytes(file).SequenceEqual(before),Lang.T("存档已更新，请重新读取","The save has changed. Reload it before editing."));
 string temp=file+"."+Guid.NewGuid()+".tmp";
 try{
 File.WriteAllBytes(temp,after);Check(File.ReadAllBytes(temp).SequenceEqual(after));
 Check(File.ReadAllBytes(file).SequenceEqual(before),Lang.T("存档已更新，请重新读取","The save has changed. Reload it before editing."));
 using(var stream=new FileStream(backup,FileMode.CreateNew))stream.Write(before,0,before.Length);
 Check(File.ReadAllBytes(backup).SequenceEqual(before)&&File.ReadAllBytes(file).SequenceEqual(before),Lang.T("文件发生变化，已停止写入","The file changed. Write canceled."));
 File.Replace(temp,file,null);
 Check(File.ReadAllBytes(file).SequenceEqual(after),Lang.T("写入校验失败，请检查自动备份","Verification failed. Check the automatic backup."));
 }finally{if(File.Exists(temp))File.Delete(temp);}
 }
}


static class Lang {
    public static bool English;
    public static string T(string zh,string en){return English?en:zh;}
}
class Lite:Form {
    string home=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"BacchusQuick");
    string file,folder;
    Save s;
    TextBox path=new TextBox{ReadOnly=true,Width=440};
    Label status=new Label{Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft};
    TableLayoutPanel body=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=1};
    Dictionary<string,NumericUpDown> nums=new Dictionary<string,NumericUpDown>();
    Color dark=Color.FromArgb(35,40,62),berry=Color.FromArgb(135,38,78);
    string FixedPath{get{return Path.Combine(home,"fixed-v1.txt");}}
    string LanguagePath{get{return Path.Combine(home,"language.txt");}}
    void ReadLanguage(){
        try{Lang.English=File.Exists(LanguagePath)&&File.ReadAllText(LanguagePath).Trim()=="en";}
        catch(IOException){Lang.English=false;}catch(UnauthorizedAccessException){Lang.English=false;}
    }
    public Lite(bool run){
        if(run)ReadLanguage();
        Text=Lang.T("酒鬼女神的酒诡修改器  v1.1.1","Drunken Goddess Reflux Editor  v1.1.1"); Font=new Font("Microsoft YaHei UI",10);
        ForeColor=dark;BackColor=Color.FromArgb(243,244,248);
        ClientSize=new Size(815,Math.Min(756,Screen.PrimaryScreen.WorkingArea.Height-60));
        MinimumSize=new Size(780,540);StartPosition=FormStartPosition.CenterScreen;
        var page=new TableLayoutPanel{Dock=DockStyle.Fill,Padding=new Padding(12),RowCount=5,ColumnCount=1};
        foreach(int n in new[]{52,48,0,50,38})page.RowStyles.Add(n==0?new RowStyle(SizeType.Percent,100):new RowStyle(SizeType.Absolute,n));
        page.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));Controls.Add(page);
        var header=new TableLayoutPanel{Dock=DockStyle.Fill,BackColor=dark,ColumnCount=2,RowCount=1};
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,136));
        var title=new Label{Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft,ForeColor=Color.White,Font=new Font(Font.FontFamily,13,FontStyle.Bold)};
        var language=new ComboBox{Name="Language",DropDownStyle=ComboBoxStyle.DropDownList,Width=116,Anchor=AnchorStyles.Left,AccessibleName="语言 / Language"};
        language.Items.AddRange(new object[]{"简体中文","English"});language.SelectedIndex=Lang.English?1:0;
        header.Controls.Add(title,0,0);header.Controls.Add(language,1,0);page.Controls.Add(header,0,0);
        var open=B("",Browse);var reload=B("",()=>{if(s==null)Browse();else Open(file);});
        page.Controls.Add(Bar(open,path,reload),0,1);
        foreach(int n in new[]{50,50})body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,n));
        page.Controls.Add(body,0,2);
        reminder=Txt(Lang.T("读档后请点「保存修改」生效。","After loading, click Apply to save changes."),470,34);
        var apply=B("",Apply,true);var slot=B("",Snapshot);var load=B("",LoadSlot);
        page.Controls.Add(Bar(apply,slot,load,reminder),0,3);
        page.Controls.Add(status,0,4);
        Action render=()=>{
            Text=Lang.T("酒鬼女神的酒诡修改器","Drunken Goddess Reflux Editor")+"  v1.1.1";
            title.Text="   "+Text;
            open.Text=Lang.T("选择存档文件","Open save");reload.Text=Lang.T("重新读取","Reload");
            apply.Text=Lang.T("保存修改","Apply");slot.Text=Lang.T("存档","Save slot");load.Text=Lang.T("读档","Load");
            status.ForeColor=dark;
            if(s==null){
                reminder.Text=Lang.T("读档后请点「保存修改」生效。","After loading, click Apply to save changes.");
                status.Text=Lang.T("选择游戏实际使用的 GameData.sav。选择备份只会修改备份。","Select the active GameData.sav. Editing a backup only changes the backup.");
                Build();return;
            }
            var values=nums.ToDictionary(x=>x.Key,x=>x.Value.Value);
            syncing=true;
            try{
                Display(s,staged);
                foreach(var pair in values)nums[pair.Key].Value=pair.Value;
                UpdateLabels();
            }finally{syncing=false;}
            if(staged==null)Notice(Lang.T("已切换语言，当前编辑内容已保留。","Language changed. Your edits are preserved."));
        };
        render();
        language.SelectedIndexChanged+=(o,e)=>Guard(()=>{
            ValidateChildren();Lang.English=language.SelectedIndex==1;
            render();
            Directory.CreateDirectory(home);File.WriteAllText(LanguagePath,Lang.English?"en":"zh");
        });
        if(run)Shown+=(o,e)=>Guard(StartEditor);
        FormClosing+=(o,e)=>{if(!Discard())e.Cancel=true;};
    }
    void Guard(Action a){try{a();}catch(Exception e){MessageBox.Show(this,e.Message,Lang.T("未完成","Action failed"),MessageBoxButtons.OK,MessageBoxIcon.Warning);}}
    void Ready(){Save.Check(s!=null,Lang.T("请先选择 GameData.sav","Select GameData.sav first."));}
    bool Ask(string x){return MessageBox.Show(this,x,Lang.T("确认","Confirm"),MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)==DialogResult.Yes;}
    bool Discard(){return s==null||(staged==null&&Changes().Count==0)||Ask(Lang.T("放弃未保存的修改或读档预览？","Discard the preview or unsaved changes?"));}
    Label Txt(string t,int width,int h=31){return new Label{Text=t,Width=width,Height=h,TextAlign=ContentAlignment.MiddleLeft};}
    Button B(string t,Action fn,bool prime=false){
        var b=new Button{Text=t,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,FlatStyle=FlatStyle.Flat,Padding=new Padding(6,1,6,1),ForeColor=prime?Color.White:dark,BackColor=prime?berry:Color.FromArgb(225,229,240)};
        b.FlatAppearance.BorderSize=0;b.Click+=(o,e)=>Guard(fn);return b;
    }
    FlowLayoutPanel Bar(params Control[] controls){
        var row=new FlowLayoutPanel{Dock=DockStyle.Fill,WrapContents=false,AutoScroll=true};
        row.Controls.AddRange(controls);return row;
    }
    FlowLayoutPanel Panel(int i,string title,string desc){
        var p=new FlowLayoutPanel{Dock=DockStyle.Fill,BackColor=Color.White,FlowDirection=FlowDirection.TopDown,WrapContents=false,AutoScroll=true,Padding=new Padding(8)};
        var header=Txt(title,320,36);header.Font=new Font(Font.FontFamily,12,FontStyle.Bold);header.ForeColor=berry;
        p.Controls.Add(header);p.Controls.Add(Txt(desc,306,52));body.Controls.Add(p,i,0);return p;
    }
    const string Bonus="PersistentAlcoholMaxBonus";
    static readonly int[] drinkFor={0,0,0,0,90,60,80,110,50,70,100};
    static bool Available(Save save,int id){return id<=3||save.drinks.Contains(drinkFor[id]);}
    int Original(string key){
        if(key=="LP"&&s.vals.ContainsKey(key))return Math.Max(0,Math.Min(3,s.vals[key]));
        if(key=="GameLevel"&&!s.vals.ContainsKey(key))return 1;
        if(key=="NextRound")return checked(Original("LevelWinCount")+1);
        if(key=="PlayerLevel"&&!s.vals.ContainsKey(key)&&s.vals.ContainsKey("TotalXP"))return LevelAt(s.vals["TotalXP"]);
        int id;
        if(key.StartsWith("rank")&&int.TryParse(key.Substring(4),out id)&&id>=1&&id<=10){
            if(!Available(s,id))return 0;
            int upgrades=s.vals.ContainsKey(key)?s.vals[key]:0;
            return 1+Math.Min(3,Math.Max(0,upgrades));
        }
        return s.vals.ContainsKey(key)?s.vals[key]:key=="PlayerLevel"?1:0;
    }
    // Total XP required on entry to each level, reconstructed for game version 1.0.2.
    static readonly int[] NormalXP={0,30,63,100,141,186,236,290,349,413,482,557,637,723,815,913,1018,1129,1247,1372};
    static readonly int[] HardXP={0,33,71,115,165,222,286,357,436,523,619,724,838,962,1096,1241,1397,1564,1743,1934};
    bool HardMode{get{return s!=null&&s.hard;}}
    int[] XP{get{return HardMode?HardXP:NormalXP;}}
    int LevelAt(int xp){return Math.Max(1,XP.Count(t=>t<=xp));}
    int StartXP(int level){return XP[Math.Max(1,Math.Min(20,level))-1];}
    bool syncing;
    long Total(){
        int lv=(int)nums["PlayerLevel"].Value;
        long baseValue=s.vals.ContainsKey("AlcoholMax")?(long)Original("AlcoholMax")-Original(Bonus):14+Original("PlayerLevel");
        return baseValue+lv-Original("PlayerLevel")+(long)nums[Bonus].Value;
    }
    Label totalLabel,xpInfo;
    void UpdateLabels(){
        int level=(int)nums["PlayerLevel"].Value;
        int xp=(int)nums["TotalXP"].Value;
        bool aligned=LevelAt(xp)==level;
        xpInfo.ForeColor=aligned?dark:berry;
        xpInfo.Text=(HardMode?Lang.T("困难","Hard"):Lang.T("普通","Normal"))+" · "+(aligned?(level==20?Lang.T("已满级","Max level"):Lang.T("距下一级还差 ","Next level in ")+(XP[level]-xp)+Lang.T(" 经验"," XP")):Lang.T("经验估算 ","XP implies Lv. ")+LevelAt(xp)+Lang.T(" 级，保留存档等级",". Saved level kept."));
        long total=Total();
        totalLabel.Text=Lang.T("总酒量  ","Limit: ")+total;
        totalLabel.ForeColor=total>0&&total<=int.MaxValue?berry:Color.Red;
    }
    void WatchTyping(NumericUpDown field){
        var editor=field.Controls.OfType<TextBox>().FirstOrDefault();
        if(editor==null)return;
        editor.TextChanged+=(o,e)=>{
            if(syncing||!editor.Focused)return;
            int typed;
            if(!int.TryParse(editor.Text,out typed)||typed<field.Minimum||typed>field.Maximum)return;
            int caret=editor.SelectionStart;
            if(field.Value!=typed)field.Value=typed;
            editor.Select(Math.Min(editor.Text.Length,caret),0);
        };
    }
    void Link(bool levelChanged){
        if(syncing)return;
        syncing=true;
        try{
            var lv=nums["PlayerLevel"];var xp=nums["TotalXP"];
            if(levelChanged)xp.Value=StartXP((int)lv.Value);
            else lv.Value=LevelAt((int)xp.Value);
            UpdateLabels();
        }finally{syncing=false;}
    }
    void SetAll(IEnumerable<int> ids,int value){foreach(int i in ids)nums["rank"+i].Value=value;}
    void RankRow(FlowLayoutPanel p,int id){
        var k="rank"+id;int v=Original(k);
        var n=new NumericUpDown{Width=56,Minimum=id<=3?1:0,Maximum=4,Value=v,TextAlign=HorizontalAlignment.Center};
        var state=Txt("",90,24);
        Action update=()=>{
            state.Text=n.Value==0?Lang.T("未解锁","Locked"):n.Value==4?Lang.T("满级","Max"):n.Value+Lang.T(" 级"," / 4");
            state.ForeColor=n.Value==0?Color.DimGray:n.Value==4?berry:dark;
            n.BackColor=n.Value==v?Color.White:Color.LemonChiffon;
        };
        n.ValueChanged+=(o,e)=>update();update();
        var row=Bar(Txt(Card(id),144,24),n,state);
        row.Dock=DockStyle.None;row.Width=308;row.Height=34;row.Margin=Padding.Empty;
        p.Controls.Add(row);nums.Add(k,n);
    }
    string Receipt{get{return Path.Combine(folder,"last-write.txt");}}
    string Readback(){
        if(!File.Exists(Receipt))return "";
        var diff=new List<string>();
        var labels=new Dictionary<string,string>{{"PlayerLevel",Lang.T("等级","Level")},{"TotalXP",Lang.T("经验","XP")},{"AlcoholMax",Lang.T("总酒量","Capacity")},{Bonus,Lang.T("血量加成","Bonus")}};
        foreach(string line in File.ReadAllLines(Receipt)){
            var a=line.Split('=');
            if(a.Length!=2||!labels.ContainsKey(a[0]))continue;
            string current=s.vals.ContainsKey(a[0])?Original(a[0]).ToString():Lang.T("未单存","Default");
            diff.Add(labels[a[0]]+" "+a[1]+" → "+current);
        }
        return diff.Count==0?"":Lang.T("上次写入 → 当前磁盘    ","Last write → disk    ")+string.Join("    ",diff);
    }
    const string Initial="InitialActiveTrickCount";

    void AddNumber(FlowLayoutPanel p,string key,string label,bool rank){
        if(!s.vals.ContainsKey(key)&&!new[]{"PlayerLevel","TotalXP",Bonus,"AlcoholMax","LP"}.Contains(key))return;
        int v=Original(key);
        var n=new NumericUpDown{Width=88,Maximum=key=="LP"?3:key==Initial?Math.Max(9,v):key=="PlayerLevel"?Math.Max(20,v):int.MaxValue,Minimum=key=="LP"?0:key==Initial?Math.Min(0,v):key==Bonus?int.MinValue:Math.Min(v,key=="PlayerLevel"?1:0),Value=v,TextAlign=HorizontalAlignment.Center};
        n.ValueChanged+=(o,e)=>{n.BackColor=n.Value==v?Color.White:Color.LemonChiffon;};
        n.Margin=new Padding(3,1,3,1);var row=Bar(Txt(label,rank?116:135,24),n);row.Dock=DockStyle.None;row.Width=rank?222:238;row.Height=rank?30:34;row.Margin=Padding.Empty;
        p.Controls.Add(row);nums.Add(key,n);
    }
    void AddProgress(FlowLayoutPanel panel){
        var level=Original("GameLevel");var round=Original("NextRound");
        var hint=Txt("",331,48);
        var bar=Bar();bar.Dock=DockStyle.None;bar.Width=337;bar.Height=34;bar.Margin=Padding.Empty;
        Action<string,string,int,int> add=(key,title,v,max)=>{
            var input=new NumericUpDown{Minimum=Math.Min(v,1),Maximum=Math.Max(v,max),Value=v,Width=61,TextAlign=HorizontalAlignment.Center};
            nums.Add(key,input);bar.Controls.Add(Txt(title,77,26));bar.Controls.Add(input);
            input.ValueChanged+=(o,e)=>{
                input.BackColor=input.Value==v?Color.White:Color.LemonChiffon;
                hint.Text=Lang.T("预计第 ","Stage ")+nums["GameLevel"].Value+Lang.T(" 级第 "," / Round ")+nums["NextRound"].Value+Lang.T(" 轮，写入本级 "," (")+(nums["NextRound"].Value-1)+Lang.T(" 胜。"," wins)");
                hint.ForeColor=berry;
            };
        };
        add("GameLevel",Lang.T("游戏等级","Stage"),level,5);add("NextRound",Lang.T("预计轮次","Round"),round,99);
        hint.Text=Lang.T("轮次按本级胜场 + 1 估算。跨级不补剧情、钥匙或奖励，建议先存档。","Round ≈ stage wins + 1. Skipping stages won't grant story items. Save a slot first.");
        panel.Controls.Add(bar);panel.Controls.Add(hint);
    }
    void Build(){
        body.SuspendLayout();while(body.Controls.Count>0)body.Controls[0].Dispose();nums.Clear();
        var stat=Panel(0,Lang.T("01   游戏进度与角色","01   Progress and stats"),"");stat.Controls[1].Visible=false;
        var ranks=Panel(1,Lang.T("02   卡牌等级","02   Card levels"),Lang.T("基础卡从 1 级起。特殊卡 0 级未解锁。4 为满级，实战效果还受醉酒度限制。","Basic cards start at 1. 0 = locked, 4 = max. Intoxication also affects cards."));
        if(s!=null){
            AddProgress(stat);
            AddNumber(stat,"PlayerLevel",Lang.T("角色等级","Player level"),false);
            AddNumber(stat,"TotalXP",Lang.T("总经验","Total XP"),false);
            xpInfo=Txt("",332);stat.Controls.Add(xpInfo);
            progress=Txt("",329,68);progress.ForeColor=berry;progress.AutoEllipsis=true;stat.Controls.Add(progress);
            totalLabel=Txt("",146,29);totalLabel.Font=new Font(Font.FontFamily,11,FontStyle.Bold);
            AddNumber(stat,Bonus,Lang.T("血量加成","Bonus"),false);
            var bonusBox=nums[Bonus];var bonusRow=(FlowLayoutPanel)bonusBox.Parent;
            bonusRow.Width=315;bonusRow.Controls[0].Width=70;bonusBox.Width=75;bonusRow.Controls.Add(totalLabel);
            nums["PlayerLevel"].ValueChanged+=(o,e)=>Link(true);
            nums["TotalXP"].ValueChanged+=(o,e)=>Link(false);
            nums[Bonus].ValueChanged+=(o,e)=>UpdateLabels();
            WatchTyping(nums["PlayerLevel"]);WatchTyping(nums["TotalXP"]);WatchTyping(nums[Bonus]);
            UpdateLabels();
            stat.Controls.Add(Txt(Lang.T("总酒量只读，按基础酒量与加成合计。等级每升一级，预计基础酒量增加 1。","Capacity ≈ base + bonus. Each level adds about 1 to base capacity."),294,53));
            AddNumber(stat,"LP",Lang.T("剩余生命数量","Lives left"),false);
            if(s.vals.ContainsKey("LP") && s.vals["LP"]!=Original("LP"))
                stat.Controls.Add(Txt(Lang.T("原值超出 0–3，未调整时保留原值。","Outside 0–3. Unedited value is preserved."),328,42));
            AddNumber(stat,Initial,Lang.T("初始手牌（0–9）","Initial hand (0–9)"),false);
            if(nums.ContainsKey(Initial)){
                var n=nums[Initial];
                n.Maximum=9;n.Minimum=0;n.Value=Math.Max(0,Math.Min(9,Original(Initial)));
                var hint=Txt(Original(Initial)>9?Lang.T("原值超限，请按游戏实际容量调低后保存。","Out of range. Check your hand limit before applying."):Lang.T("请勿超过游戏当前手牌容量，过高可能异常。","Stay within your in-game hand limit to avoid errors."),330,44);
                hint.ForeColor=berry;stat.Controls.Add(hint);
            }
            AddNumber(stat,"Coins",Lang.T("金币","Coins"),false);

            var ids=Enumerable.Range(1,10).ToList();
            var actions=Bar(B(Lang.T("全解锁","Unlock all"),()=>SetAll(ids.Where(i=>nums["rank"+i].Value==0),1)),B(Lang.T("全满级","Max all"),()=>SetAll(ids,4)),B(Lang.T("重置选择","Reset"),()=>{foreach(int i in ids)nums["rank"+i].Value=Original("rank"+i);}));
            actions.Width=334;actions.Height=44;actions.Dock=DockStyle.None;ranks.Controls.Add(actions);
            foreach(var id in ids)RankRow(ranks,id);
        }
        body.ResumeLayout(true);
    }
    string localRoot=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
    string saveDir;
    bool IsGame(string f){
        try{if(!Path.IsPathRooted(f)||f.StartsWith(@"\\")||!File.Exists(f)||new FileInfo(f).Length>16777216)return false;
            new Save(File.ReadAllBytes(f));return true;
        }catch{return false;}
    }
    string FindSave(){
        saveDir=null;
        try{if(File.Exists(FixedPath)){
            var last=File.ReadAllText(FixedPath).Trim();
            if(IsGame(last))return last;
        }}catch(IOException){}catch(UnauthorizedAccessException){}
        var candidates=new List<string>();
        foreach(var project in new[]{"Bacchus","PUKEY_GODDESS_SHOT_TRICK"}){
            var root=Path.Combine(localRoot,project,"Saved","SaveGames");
            if(!Directory.Exists(root))continue;
            if(saveDir==null)saveDir=root;
            try{
                foreach(var dir in new[]{root}.Concat(Directory.GetDirectories(root).Where(x=>Regex.IsMatch(Path.GetFileName(x),@"^\d+$")))){
                    var f=Path.Combine(dir,"GameData.sav");
                    if(File.Exists(f))candidates.Add(f);
                }
            }catch(IOException){return null;}catch(UnauthorizedAccessException){return null;}
        }
        return candidates.Count==1&&IsGame(candidates[0])?candidates[0]:null;
    }
    void StartEditor(){
        var candidate=FindSave();
        if(candidate==null){
            status.Text=Lang.T("未能确定唯一存档。请先在游戏中保存一次，再选择 GameData.sav。","No unique save found. Save in the game first, then select GameData.sav.");
            Browse();return;
        }
        Open(candidate);
    }
    void Browse(){
        using(var dialog=new OpenFileDialog{Title=Lang.T("选择游戏正在使用的 GameData.sav","Select the active GameData.sav"),Filter=Lang.T("游戏进度|GameData.sav|存档|*.sav","Game progress|GameData.sav|Save files|*.sav"),RestoreDirectory=true}){
            if(file!=null)dialog.InitialDirectory=Path.GetDirectoryName(file);
            else if(saveDir!=null)dialog.InitialDirectory=saveDir;
            if(dialog.ShowDialog()==DialogResult.OK)Open(dialog.FileName);
        }
    }
    void Open(string f){
        if(!Discard())return;
        f=Path.GetFullPath(f);
        Save.Check(!f.StartsWith(home+"\\",StringComparison.OrdinalIgnoreCase),Lang.T("请选择正式进度，避免修改自动备份。","Select the live save. Automatic backups cannot be edited directly."));
        Save.Check(!f.StartsWith(Path.GetFullPath(shelf)+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase),Lang.T("要载入存档目录的副本，请用下方的「读档」按钮。","Use Load to preview a saved slot."));
        var data=new Save(File.ReadAllBytes(f));
        string hash=BitConverter.ToString(System.Security.Cryptography.SHA256.Create().ComputeHash(Encoding.UTF8.GetBytes(f.ToUpperInvariant()))).Replace("-","").Substring(0,16);
        string dest=Path.Combine(home,hash,"Lite");Directory.CreateDirectory(dest);
        if(!File.Exists(FixedPath)||File.ReadAllText(FixedPath)!=f)File.WriteAllText(FixedPath,f);
        baseline=data.bytes;file=f;folder=dest;path.Text=f;path.SelectionStart=f.Length;path.ScrollToCaret();Display(data,null);status.ForeColor=dark;
        status.Text=Lang.T("已读取   ·   请核对路径。联动为修改器预估，游戏可能重新计算。","Loaded. Check the file path. The game may recalculate estimated values.");
        var receipt=Readback();if(receipt.Length>0)status.Text=receipt;
    }
    Dictionary<string,int> Changes(){
        var d=nums.Where(x=>x.Value.Value!=Original(x.Key)).ToDictionary(x=>x.Key,x=>(int)x.Value.Value);

        if(d.ContainsKey("PlayerLevel")||d.ContainsKey(Bonus)){
            long total=Total();
            if(total!=Original("AlcoholMax"))d["AlcoholMax"]=(int)Math.Max(int.MinValue,Math.Min(int.MaxValue,total));
        }
        return d;
    }
    // Archive the current on-disk progress, not unsaved editor values.
    string shelf=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"存档");
    byte[] baseline;
    string staged;
    Label progress= new Label();
    Label reminder= new Label();
    static readonly string[] names={"空位","查验","双杯双饮","冷静","恶魔的祝福","错乱之钟","碎杯破局","兴奋剂","天堂地狱","呕吐之吻","重置一饮"};
    static readonly string[] englishNames={"Empty","Inspect","Double Drink","Calm","Devil's Blessing","Chaos Bell","Glass Break","Stimulant","Heaven or Hell","Pukey Kiss","Reset Shot"};
    static string Card(int id){
        if(id>=0&&id<names.Length)return Lang.English?englishNames[id]:names[id];
        return Lang.T("未知卡牌（原存档）","Unknown card");
    }
    static string Info(Save data){
        Func<string,int,int> val=(key,fallback)=>data.vals.ContainsKey(key)?data.vals[key]:fallback;
        return Lang.T("角色 ","Level ")+val("PlayerLevel",(data.hard?HardXP:NormalXP).Count(t=>t<=val("TotalXP",0)))+Lang.T(" 级    游戏等级 ","    Stage ")+val("GameLevel",1)+Lang.T("    累计索引 ","    Index ")+val("ClearRoundIndex",0)+Lang.T("    本级胜场 ","    Wins ")+val("LevelWinCount",0)+Lang.T("    金币 ","    Coins ")+val("Coins",0);
    }
    void Notice(string message,bool warn=false){
        status.ForeColor=warn?berry:dark;status.Text=message;
    }
    void Display(Save data,string source){
        staged=source;s=data;Build();
        reminder.Text=source==null?Lang.T("存档复制磁盘进度。读档后请点「保存修改」生效。","Save slot copies disk data. After loading, click Apply."):Lang.T("尚未生效！请点「保存修改」写入完整进度。","Preview only. Click Apply to replace the active save.");
        reminder.ForeColor=source==null?dark:berry;
        progress.Text=(source==null?Lang.T("原存档进度","Saved progress"):Lang.T("预览  ","Preview: ")+source)+"\r\n"+Info(data).Replace(Lang.T("    累计索引","    Index "),Lang.T("\r\n通关索引","\r\nIndex "));
        if(source!=null)Notice(Lang.T("正在预览「","Previewing “")+source+Lang.T("」。请点「保存修改」才会替换游戏进度。点「重新读取」可取消。","”. Click Apply to write the save or Reload to cancel."),true);
    }
    void EnsureShelf(){
        Ready();
        Directory.CreateDirectory(shelf);
    }
    string NextName(){
        EnsureShelf();
        for(int i=1;;i++)if(!File.Exists(Path.Combine(shelf,Lang.T("存档","Slot ")+i+".sav")))return Lang.T("存档","Slot ")+i;
    }
    string Archive(string label){
        EnsureShelf();
        label=label.Trim();
        if(label.EndsWith(".sav",StringComparison.OrdinalIgnoreCase))label=label.Substring(0,label.Length-4).Trim();
        Save.Check(label.Length>0&&label.Length<=64&&label.IndexOfAny(Path.GetInvalidFileNameChars())<0&&!label.EndsWith(".")&&
            !Regex.IsMatch(label,@"^(con|prn|aux|nul|com[0-9]|lpt[0-9])(\.|$)",RegexOptions.IgnoreCase),Lang.T("请输入合法的存档名（1 至 64 个字符）。","Enter a valid slot name (1–64 characters)."));
        string dest=Path.Combine(shelf,label+".sav");
        Save.Check(!label.Equals("GameData",StringComparison.OrdinalIgnoreCase),Lang.T("请使用其他名称，避免与正式存档混淆。","Use a different name to avoid confusion with the active save."));
        Save.Check(!File.Exists(dest),Lang.T("重名存档已存在。请换个名字，旧进度会保留。","This slot already exists. Choose a different name."));
        byte[] bytes=File.ReadAllBytes(file);new Save(bytes);
        string tmp=Path.Combine(shelf,Guid.NewGuid()+".tmp");
        try{
            File.WriteAllBytes(tmp,bytes);
            Save.Check(File.ReadAllBytes(tmp).SequenceEqual(bytes)&&File.ReadAllBytes(file).SequenceEqual(bytes),Lang.T("游戏进度刚刚变动，请再次存档。","The game save changed. Try saving the slot again."));
            File.Move(tmp,dest);
        }finally{if(File.Exists(tmp))File.Delete(tmp);}
        return dest;
    }
    void Snapshot(){
        EnsureShelf();
        using(var dialog=new Form{Text=Lang.T("存档","Save slot"),Font=Font,StartPosition=FormStartPosition.CenterParent,FormBorderStyle=FormBorderStyle.FixedDialog,MinimizeBox=false,MaximizeBox=false,ClientSize=new Size(530,227)}){
            var name=new TextBox{Left=18,Top=80,Width=490,Text=NextName(),MaxLength=64};
            var help=Txt(Lang.T("将当前游戏文件完整复制到存档目录。\r\n不包含尚未保存的修改或读档预览。可直接使用默认名。","Copies the game file on disk to the slots folder.\r\nUnsaved edits and previews are excluded."),490,56);help.Location=new Point(18,12);
            var where=new TextBox{Left=18,Top=119,Width=490,ReadOnly=true,Text=shelf};
            var ok=B(Lang.T("确认存档","Save slot"),()=>{
                var dest=Archive(name.Text);
                Notice(Lang.T("已保存 ","Saved ")+Path.GetFileName(dest)+(staged==null?Lang.T("。","."):Lang.T("。预览仍未生效，请点「保存修改」。",". Click Apply to write the pending preview.")),staged!=null);
                dialog.DialogResult=DialogResult.OK;
            },true);
            var cancel=B(Lang.T("取消","Cancel"),()=>dialog.Close());cancel.DialogResult=DialogResult.Cancel;
            ok.Location=new Point(18,166);cancel.Location=new Point(140,166);
            dialog.Controls.AddRange(new Control[]{name,help,where,ok,cancel});
            dialog.AcceptButton=ok;dialog.CancelButton=cancel;dialog.Shown+=(o,e)=>name.SelectAll();dialog.ShowDialog(this);
        }
    }
    bool Stage(string src,Form owner=null){
        Ready();
        var candidate=new Save(File.ReadAllBytes(src));
        if((staged!=null||Changes().Count!=0)&&MessageBox.Show(owner??this,Lang.T("放弃当前预览或未保存的修改？","Discard the preview or unsaved edits?"),Lang.T("读档","Load"),MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return false;
        // Keep the actual destination and its before-image separate from the staged progress.
        var disk=File.ReadAllBytes(file);new Save(disk);
        baseline=disk;Display(candidate,Path.GetFileNameWithoutExtension(src));return true;
    }
    bool DeleteSlot(string selected,Func<string,bool> confirm){
        Ready();
        var target=Path.GetFullPath(selected);
        Save.Check(String.Equals(Path.GetDirectoryName(target),Path.GetFullPath(shelf),StringComparison.OrdinalIgnoreCase)
            &&String.Equals(Path.GetExtension(target),".sav",StringComparison.OrdinalIgnoreCase)
            &&!String.Equals(target,file,StringComparison.OrdinalIgnoreCase)
            &&File.Exists(target)&&(File.GetAttributes(target)&FileAttributes.ReparsePoint)==0
            &&(File.GetAttributes(shelf)&FileAttributes.ReparsePoint)==0,Lang.T("只能删除存档目录中的手动存档。","Only manual slots in the slots folder can be deleted."));
        var info=new FileInfo(target);var time=info.LastWriteTimeUtc;var size=info.Length;
        if(!confirm(Path.GetFileName(target)))return false;
        info.Refresh();
        Save.Check(info.Exists&&info.Length==size&&info.LastWriteTimeUtc==time,Lang.T("存档已变化，请重新打开读档列表。","This slot changed. Reopen the list."));
        File.Delete(target);return true;
    }
    void LoadSlot(){
        EnsureShelf();
        using(var dialog=new Form{Text=Lang.T("读档   ·   选择要预览的进度","Load a save preview"),Font=Font,StartPosition=FormStartPosition.CenterParent,ClientSize=new Size(810,432),MinimumSize=new Size(700,400)}){
            var list=new ListView{Dock=DockStyle.Fill,View=View.Details,FullRowSelect=true,MultiSelect=false,HideSelection=false,HeaderStyle=ColumnHeaderStyle.Nonclickable};
            list.Columns.Add(Lang.T("存档名","Slot"),190);list.Columns.Add(Lang.T("保存时间","Saved on"),148);list.Columns.Add(Lang.T("进度","Progress"),440);
            var history=new CheckBox{Text=Lang.T("查看自动备份","Auto backups"),AutoSize=true,Margin=new Padding(9,10,4,2)};
            var notice=Txt(Lang.T("只载入预览。回到主界面后，点击「保存修改」才能让游戏使用这份进度。","Loading opens a preview. Click Apply in the main window to replace the active save."),765,48);
            notice.Dock=DockStyle.Top;notice.ForeColor=berry;
            Action refresh=()=>{
                list.Items.Clear();
                foreach(var f in Directory.GetFiles(history.Checked?folder:shelf,"*.sav").OrderByDescending(x=>File.GetLastWriteTimeUtc(x))){
                    string data;
                    try{data=Info(new Save(File.ReadAllBytes(f)));}catch{data=Lang.T("无法识别，不能载入","Unsupported file");}
                    var line=new ListViewItem(new[]{Path.GetFileNameWithoutExtension(f),File.GetLastWriteTime(f).ToString("yyyy-MM-dd HH:mm"),data});
                    line.Tag=f;list.Items.Add(line);
                }
                if(list.Items.Count==0)list.Items.Add(Lang.T("暂无记录","No saves found"));
                else list.Items[0].Selected=true;
            };
            Action choose=()=>{
                Save.Check(list.SelectedItems.Count>0&&list.SelectedItems[0].Tag!=null,Lang.T("请选择一份有效存档。","Select a valid slot."));
                string f=(string)list.SelectedItems[0].Tag;
                if(!Stage(f,dialog))return;
                dialog.Close();
            };
            list.DoubleClick+=(o,e)=>Guard(choose);history.CheckedChanged+=(o,e)=>Guard(refresh);
            var remove=B(Lang.T("删除选中存档","Delete slot"),()=>{
                Save.Check(!history.Checked&&list.SelectedItems.Count==1&&list.SelectedItems[0].Tag!=null,Lang.T("请选中一份手动存档。","Select a manual slot."));
                if(DeleteSlot((string)list.SelectedItems[0].Tag,name=>MessageBox.Show(dialog,
                    Lang.T("确定永久删除「","Permanently delete “")+name+Lang.T("」吗？\n\n此操作无法撤销。游戏当前进度和自动备份不会被删除。","”?\n\nThis cannot be undone. Your active save and automatic backups will be kept."),
                    Lang.T("确认删除存档","Confirm deletion"),MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)==DialogResult.Yes)){
                    refresh();list.SelectedItems.Clear();Notice(Lang.T("已删除选中的手动存档。","Manual slot deleted."));
                }
            });
            remove.ForeColor=berry;remove.Enabled=false;
            Action sync=()=>remove.Enabled=!history.Checked&&list.SelectedItems.Count==1&&list.SelectedItems[0].Tag!=null;
            list.SelectedIndexChanged+=(o,e)=>sync();history.CheckedChanged+=(o,e)=>sync();
            dialog.Shown+=(o,e)=>sync();
            var bottom=Bar(B(Lang.T("载入预览","Preview"),choose,true),remove,B(Lang.T("取消","Cancel"),()=>dialog.Close()),history,B(Lang.T("打开目录","Open folder"),()=>Process.Start("explorer.exe","\""+(history.Checked?folder:shelf)+"\"")));
            bottom.Dock=DockStyle.Bottom;bottom.Height=50;
            dialog.Controls.Add(list);dialog.Controls.Add(notice);dialog.Controls.Add(bottom);
            refresh();dialog.ShowDialog(this);
        }
    }

    void Apply(){
        Ready();ValidateChildren();
        var d=Changes();
        Save.Check(staged!=null||d.Count>0,Lang.T("没有需要保存的修改。","No changes to apply."));
        if(d.ContainsKey("PlayerLevel"))Save.Check(d["PlayerLevel"]>=1&&d["PlayerLevel"]<=20,Lang.T("角色等级范围是 1–20。","Player level must be between 1 and 20."));
        if(d.ContainsKey("AlcoholMax")||d.ContainsKey(Bonus))Save.Check(Total()>=1&&Total()<=int.MaxValue,Lang.T("总酒量必须为正整数，请调整血量加成。","Capacity must be positive. Adjust the bonus."));
        if(s.vals.ContainsKey(Initial)&&Original(Initial)>=10&&!d.ContainsKey(Initial))
            throw new Exception(Lang.T("初始手牌达到 10 张或更多，可能导致异常。请先调低初始手牌。","A starting hand of 10 or more can cause errors. Lower it first."));
        var after=Prepare(d);
        if(d.ContainsKey("GameLevel")||d.ContainsKey("NextRound")){
            if(!Ask(Lang.T("预计第 ","Estimated stage ")+nums["GameLevel"].Value+Lang.T(" 级第 ",", round ")+nums["NextRound"].Value+Lang.T(" 轮（本级 "," (")+(nums["NextRound"].Value-1)+Lang.T(" 胜）。\n\n仅调整游戏等级与本级胜场。累计轮次、剧情和钥匙不变，可能出现跳级、卡关或游戏重算进度。原文件会自动备份。\n\n确认保存？"," wins).\n\nOnly the stage and its win count will change. The overall index, story and keys stay unchanged. Progress may skip, stall or be recalculated. An automatic backup will be made.\n\nApply changes?")))return;
        }
        if(!s.drinks.SequenceEqual(after.drinks)){
            var changed=Enumerable.Range(4,7).Where(id=>Available(s,id)!=Available(after,id))
                .Select(id=>Card(id)+(Available(after,id)?Lang.T("（解锁）"," (unlock)"):Lang.T("（锁定）"," (lock)")));
            if(!Ask(Lang.T("以下卡牌的可用状态发生变化，将同步调整对应的酒类列表。不会修改灵魂记录。\n\n","The corresponding drinks will change with these cards. Soul records will stay unchanged.\n\n")+string.Join("、",changed)+Lang.T("\n\n确认保存？","\n\nApply changes?")))return;
        }
        Write(after);
    }
    Save Prepare(Dictionary<string,int> ui){
        int count;
        if(ui.TryGetValue(Initial,out count))
            Save.Check(count>=0&&count<=9,Lang.T("初始手牌范围为 0–9 张。","Initial hand must be between 0 and 9."));
        var updates=new Dictionary<string,int>(ui);
        if(updates.ContainsKey("GameLevel"))Save.Check(updates["GameLevel"]>=1&&updates["GameLevel"]<=5,Lang.T("游戏等级范围为 1–5。","Stage must be between 1 and 5."));
        if(updates.ContainsKey("NextRound")){
            int round=updates["NextRound"];
            Save.Check(round>=1&&round<=99,Lang.T("预计轮次范围为 1–99。","Round must be between 1 and 99."));
            updates.Remove("NextRound");updates["LevelWinCount"]=round-1;
        }
        var drinks=s.drinks.ToList();
        foreach(int id in Enumerable.Range(1,10)){
            string key="rank"+id;
            if(!ui.ContainsKey(key))continue;
            int displayed=ui[key];
            Save.Check(displayed>=(id<=3?1:0)&&displayed<=4);
            if(id>=4){
                int drink=drinkFor[id];
                if(displayed>0&&!drinks.Contains(drink))drinks.Add(drink);
                if(displayed==0)drinks.RemoveAll(x=>x==drink);
            }
            // Level one is free: no upgrade entry. Levels 2, 3, MAX correspond to 1, 2, 3.
            int raw=Math.Max(0,displayed-1);
            if(raw==0&&!s.vals.ContainsKey(key))updates.Remove(key);else updates[key]=raw;
        }
        var after=updates.Count==0?s:s.Patch(updates);
        if(!drinks.SequenceEqual(s.drinks))after=after.WithDrinks(drinks);
        var invalid=s.Hand().Where(i=>i>=4&&i<=10&&!Available(after,i)&&Available(s,i)).Distinct().ToArray();
        Save.Check(invalid.Length==0,Lang.T("当前手牌仍包含：","Cards in your current hand: ")+string.Join("、",invalid.Select(Card))+Lang.T("。为保留现有手牌，暂不能锁定这些卡牌。",". Remove them in the game before locking them."));
        Save.Check(after.Hand().SequenceEqual(s.Hand()),Lang.T("检测到手牌变化，已停止保存。","Hand changes detected. Save canceled."));
        return after;
    }
    static bool Running(){
        foreach(string name in new[]{"PUKEY_GODDESS_SHOT_TRICK-Win64-Shipping","PUKEY_GODDESS_SHOT_TRICK"}){
            var procs=Process.GetProcessesByName(name);foreach(var p in procs)p.Dispose();if(procs.Length!=0)return true;
        }
        return false;
    }
    void Write(Save after){
        Save.Check(!Running(),Lang.T("请先正常退出游戏，再保存修改。","Exit the game before applying changes."));
        Save.Replace(file,baseline,after.bytes,Path.Combine(folder,DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss-fff")+"-"+Guid.NewGuid().ToString("N").Substring(0,5)+".sav"));
        baseline=after.bytes;Display(after,null);Notice(Lang.T("已保存完整进度。重启游戏，选择「继续游戏」。原进度可通过「读档 → 查看自动备份」找回。","Saved. Restart and choose Continue. To restore, open Load and select Auto backups."));
        try{File.WriteAllLines(Receipt,new[]{"PlayerLevel","TotalXP","AlcoholMax",Bonus}.Where(k=>s.vals.ContainsKey(k)).Select(k=>k+"="+s.vals[k]));}
        catch{Notice(Lang.T("已保存游戏进度，但未能保存对比记录。","Saved, but the comparison log could not be written."));}
    }
    [STAThread] public static void Main(){Application.EnableVisualStyles();Application.Run(new Lite(true));}
}
