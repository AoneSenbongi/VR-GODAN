using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Pipes;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
namespace StickKeyboard
{
    internal sealed class SummonPipe : IDisposable
    {
        private static string overridePipeName;
        internal static string PipeName
        {
            get
            {
                return overridePipeName??((BuildInfo.AppName=="VR GODAN"?"Meltype.Godan.":"VRStickKeyboards.")+WindowsIdentity.GetCurrent().User.Value);
            }
        }
        // Self-tests must never talk to a live installed instance (same pipe name would
        // route the requests there); use a unique pipe for the duration of the test.
        internal static void UseTestPipe()
        {
            overridePipeName="Meltype.Godan.Test."+Guid.NewGuid().ToString("N");
        }
        internal readonly string SessionId=Guid.NewGuid().ToString("N");
        private readonly Func<string,bool> command;
        private readonly Func<bool> visible;
        private readonly Thread worker;
        private volatile bool stopping;
        private NamedPipeServerStream current;
        private readonly Dictionary<string,string> replies=new Dictionary<string,string>();
        private readonly Queue<string> order=new Queue<string>();
        public SummonPipe(Func<string,bool> command,Func<bool> visible)
        {
            this.command=command;
            this.visible=visible;
            worker=new Thread(Serve)
            {
                IsBackground=true,Name="GODAN summon"
            }
            ;
            worker.Start();
        }
        private static string Read(Stream stream,int timeout)
        {
            List<byte> data=new List<byte>();
            DateTime deadline=DateTime.UtcNow.AddMilliseconds(timeout);
            while(data.Count<2048)
            {
                byte[] one=new byte[1];
                IAsyncResult pending=stream.BeginRead(one,0,1,null,null);
                int read;
                using(WaitHandle wait=pending.AsyncWaitHandle)
                {
                    int remaining=(int)(deadline-DateTime.UtcNow).TotalMilliseconds;
                    if(remaining<=0||!wait.WaitOne(remaining))throw new IOException("Pipe read timeout");
                    read=stream.EndRead(pending);
                }
                if(read==0)throw new IOException("Pipe closed");
                if(one[0]==10)return Encoding.UTF8.GetString(data.ToArray());
                data.Add(one[0]);
            }
            throw new IOException("Pipe request too large");
        }
        private static void Write(Stream stream,string value)
        {
            byte[] bytes=Encoding.UTF8.GetBytes(value+"\n");
            stream.Write(bytes,0,bytes.Length);
            stream.Flush();
        }
        private string Process(string json)
        {
            JavaScriptSerializer serializer=new JavaScriptSerializer();
            Dictionary<string,object> request=serializer.Deserialize<Dictionary<string,object>>(json);
            object v,id,c,s;
            bool shape=request!=null&&request.TryGetValue("version",out v)&&Convert.ToInt32(v)==1;
            if(!shape||!request.TryGetValue("requestId",out id)||!request.TryGetValue("command",out c))return serializer.Serialize(new
            {
                ok=false,error="invalid request"
            }
            );
            string requestId=Convert.ToString(id),action=Convert.ToString(c);
            Guid parsed;
            if(!Guid.TryParse(requestId,out parsed))return serializer.Serialize(new
            {
                ok=false,error="invalid request id"
            }
            );
            string signature=json;
            string previous;
            if(replies.TryGetValue(requestId,out previous))
            {
                string prefix=signature+"\n";
                return previous.StartsWith(prefix,StringComparison.Ordinal)?previous.Substring(prefix.Length):serializer.Serialize(new
                {
                    ok=false,error="request id reused"
                }
                );
            }
            bool valid=action=="QueryState"||request.TryGetValue("sessionId",out s)&&Convert.ToString(s)==SessionId;
            bool ok=valid&&(action=="QueryState"||((action=="Show"||action=="Hide")&&command(action)));
            string reply=serializer.Serialize(new
            {
                version=1,requestId=requestId,sessionId=SessionId,ok=ok,visible=visible(),error=ok?null:"stale session, unsupported command, or UI timeout"
            }
            );
            replies[requestId]=signature+"\n"+reply;
            order.Enqueue(requestId);
            if(order.Count>32)replies.Remove(order.Dequeue());
            return reply;
        }
        private void Serve()
        {
            while(!stopping)
            {
                try
                {
                    PipeSecurity security=new PipeSecurity();
                    security.SetAccessRuleProtection(true,false);
                    security.AddAccessRule(new PipeAccessRule(WindowsIdentity.GetCurrent().User,PipeAccessRights.FullControl,AccessControlType.Allow));
                    using(NamedPipeServerStream pipe=new NamedPipeServerStream(PipeName,PipeDirection.InOut,1,PipeTransmissionMode.Byte,PipeOptions.Asynchronous,4096,4096,security))
                    {
                        current=pipe;
                        if(stopping)break;
                        pipe.WaitForConnection();
                        if(stopping)break;
                        string request=Read(pipe,1500);
                        string reply=Process(request);
                        Write(pipe,reply);
                    }
                }
                catch(Exception error)
                {
                    if(!stopping)
                    {
                        AppLog.Write("summon_error",error.GetType().Name);
                        Thread.Sleep(50);
                    }
                }
                finally
                {
                    current=null;
                }
            }
        }
        internal static string Request(string action,string sessionId,string requestId)
        {
            using(NamedPipeClientStream pipe=new NamedPipeClientStream(".",PipeName,PipeDirection.InOut,PipeOptions.Asynchronous,TokenImpersonationLevel.Identification))
            {
                pipe.Connect(700);
                Write(pipe,new JavaScriptSerializer().Serialize(new
                {
                    version=1,requestId=requestId,command=action,sessionId=sessionId
                }
                ));
                return Read(pipe,2000);
            }
        }
        internal static string Request(string action)
        {
            JavaScriptSerializer json=new JavaScriptSerializer();
            Dictionary<string,object> state=json.Deserialize<Dictionary<string,object>>(Request("QueryState",null,Guid.NewGuid().ToString("N")));
            if(action=="QueryState")return json.Serialize(state);
            return Request(action,Convert.ToString(state["sessionId"]),Guid.NewGuid().ToString("N"));
        }
        public void Dispose()
        {
            stopping=true;
            NamedPipeServerStream pipe=current;
            if(pipe!=null)try
            {
                pipe.Dispose();
            }
            catch(ObjectDisposedException)
            {
            }
            worker.Join(2000);
        }
    }
}
