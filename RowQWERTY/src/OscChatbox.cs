using System;
using System.Collections.Generic;
using System.Net.Sockets;
using System.Text;
namespace StickKeyboard
{
    // Sends confirmed kana text to the VRChat chatbox via the OSC /chatbox/input endpoint.
    internal sealed class OscChatbox
    {
        private readonly object gate=new object();
        private UdpClient udp;
        private readonly string host;
        private readonly int port;
        public OscChatbox():this("127.0.0.1",9000){}
        public OscChatbox(string host,int port){this.host=host;this.port=port;}
        public void FillEntry(string text)
        {
            byte[] packet=EncodeChatboxInput(text);
            SendPacket(packet);
        }
        private void SendPacket(byte[] packet)
        {
            lock(gate)
            {
                if(udp==null)udp=new UdpClient(host,port);
                udp.Send(packet,packet.Length);
            }
        }
        public void Dispose()
        {
            lock(gate){if(udp!=null){udp.Close();udp.Dispose();udp=null;}}
        }
        // OSC: text, send-immediately=false, notification=false.
        internal static byte[] EncodeChatboxInput(string text)
        {
            List<byte> packet=new List<byte>();
            AppendOscString(packet,"/chatbox/input");
            AppendOscString(packet,",sFF");
            AppendOscString(packet,text??"");
            return packet.ToArray();
        }
        private static void AppendOscString(List<byte> packet,string value)
        {
            byte[] bytes=Encoding.UTF8.GetBytes(value);
            packet.AddRange(bytes);
            int padded=bytes.Length/4*4+4; // null terminator plus alignment
            for(int i=bytes.Length;i<padded;i++)packet.Add(0);
        }
    }
    // Straight romaji-to-kana mapping for the VRChat kana chat mode: no dictionary,
    // no kanji conversion. Unknown sequences (uppercase, digits, symbols) pass through.
    internal static class KanaConvert
    {
        private static readonly Dictionary<string,string> Table=BuildTable();
        private static Dictionary<string,string> BuildTable()
        {
            Dictionary<string,string> t=new Dictionary<string,string>();
            string[] aeiou={"a","i","u","e","o"};
            string[] vowels={"あ","い","う","え","お"};
            for(int v=0;v<5;v++)t.Add(aeiou[v],vowels[v]);
            // consonant + vowel rows
            string[] consonants={"k","s","t","n","h","m","r","g","z","d","b","p"};
            string[] columns={"かきくけこ","さしすせそ","たちつてと","なにぬねの","はひふへほ","まみむめも","らりるれろ","がぎぐげご","ざじずぜぞ","だぢづでど","ばびぶべぼ","ぱぴぷぺぽ"};
            for(int c=0;c<consonants.Length;c++)for(int v=0;v<5;v++)t.Add(consonants[c]+aeiou[v],columns[c].Substring(v,1));
            // irregular spellings (Hepburn)
            t["shi"]="し";t["chi"]="ち";t["tsu"]="つ";t["fu"]="ふ";t["ji"]="じ";
            // standalone y-row and w-row keys
            t["ya"]="や";t["yu"]="ゆ";t["yo"]="よ";
            t["wa"]="わ";t["wo"]="を";
            // digraphs: consonant + ya/yu/yo
            string[] digraphs={"きゃきゅきょ","しゃしゅしょ","ちゃちゅちょ","にゃにゅにょ","ひゃひゅひょ","みゃみゅみょ","りゃりゅりょ","ぎゃぎゅぎょ","じゃじゅじょ","ぢゃぢゅぢょ","びゃびゅびょ","ぴゃぴゅぴょ"};
            for(int c=0;c<consonants.Length;c++)
            {
                t[consonants[c]+"ya"]=digraphs[c].Substring(0,2);
                t[consonants[c]+"yu"]=digraphs[c].Substring(2,2);
                t[consonants[c]+"yo"]=digraphs[c].Substring(4,2);
            }
            t["ja"]="じゃ";t["ju"]="じゅ";t["jo"]="じょ";
            // Hepburn spellings for the s/t digraph rows
            t["sha"]="しゃ";t["shu"]="しゅ";t["sho"]="しょ";
            t["cha"]="ちゃ";t["chu"]="ちゅ";t["cho"]="ちょ";
            // foreign sound mappings commonly accepted by IMEs
            t["fa"]="ふぁ";t["fi"]="ふぃ";t["fe"]="ふぇ";t["fo"]="ふぉ";
            t["wi"]="うぃ";t["we"]="うぇ";
            t["she"]="しぇ";t["che"]="ちぇ";t["je"]="じぇ";
            t["va"]="ゔぁ";t["vi"]="ゔぃ";t["vu"]="ゔ";t["ve"]="ゔぇ";t["vo"]="ゔぉ";
            return t;
        }
        internal static string ToKana(string input)
        {
            if(String.IsNullOrEmpty(input))return input??"";
            StringBuilder output=new StringBuilder();
            int i=0;
            while(i<input.Length)
            {
                char c=input[i];
                if(!IsLowerLetter(c)){output.Append(c);i++;continue;}
                // doubled consonant (except n) becomes the small tsu: kka -> っk...
                if(i+1<input.Length&&input[i+1]==c&&c!='n'&&c!='y')
                {
                    output.Append('っ');i++;
                    continue;
                }
                if(c=='n')
                {
                    char next=i+1<input.Length?input[i+1]:'\0';
                    char next2=i+2<input.Length?input[i+2]:'\0';
                    // nn before a vowel/y keeps the second n available for a digraph:
                    // konnichiwa -> こ ん に ち わ
                    if(next=='n'&&(IsVowelLetter(next2)||next2=='y')){output.Append('ん');i++;continue;}
                    if(next=='n'){output.Append('ん');i+=2;continue;}
                    if(next!='\0'&&(IsVowelLetter(next)||next=='y'))
                    {
                        string kana;
                        if(i+3<=input.Length&&Table.TryGetValue(input.Substring(i,3),out kana)){output.Append(kana);i+=3;continue;}
                        if(Table.TryGetValue(input.Substring(i,2),out kana)){output.Append(kana);i+=2;continue;}
                    }
                    output.Append('ん');i++;
                    continue;
                }
                bool matched=false;
                for(int length=3;length>=2&&!matched;length--)
                {
                    if(i+length>input.Length)continue;
                    string kana;
                    if(Table.TryGetValue(input.Substring(i,length),out kana)){output.Append(kana);i+=length;matched=true;}
                }
                if(matched)continue;
                string kanaSingle;
                if(Table.TryGetValue(input.Substring(i,1),out kanaSingle))output.Append(kanaSingle);
                else output.Append(c);
                i++;
            }
            return output.ToString();
        }
        private static bool IsLowerLetter(char c){return c>='a'&&c<='z';}
        private static bool IsVowelLetter(char c){return c=='a'||c=='i'||c=='u'||c=='e'||c=='o';}
    }
}
