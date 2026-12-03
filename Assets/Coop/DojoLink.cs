using System;
using System.Collections.Concurrent;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using UnityEngine;

namespace QuestSealDojo
{
    [Serializable] public class DojoPlayer { public int id,hands; public float yaw; public Vector3 h,l,r; }
    [Serializable] public class DojoMob { public int id,hp,affinity; public Vector3 p; }
    [Serializable] public class DojoPacket
    {
        public string k,text;
        public int id,seq,rune,power,weave,form,reaction,phase,ward,round;
        public Vector3 p,d;
        public DojoPlayer[] players;
        public DojoMob[] mobs;
    }
    [Serializable] public class DojoCast { public string k="cast"; public int seq,rune,power,weave,form; public float reach; public Vector3 p,d; }
    [Serializable] public class DojoPose { public string k="pose"; public int hands; public float yaw; public Vector3 h,l,r; }

    public sealed class DojoLink : IDisposable
    {
        public const int Port=39438;
        public const string Closed="{\"k\":\"closed\"}";
        static readonly byte[] Find=Encoding.ASCII.GetBytes("DOJO/4 FIND");
        readonly ConcurrentQueue<string> input=new ConcurrentQueue<string>(), output=new ConcurrentQueue<string>();
        readonly Thread worker;
        readonly int port;
        volatile bool stop;
        volatile string direct;
        volatile TcpClient active;
        volatile string latestPose;
        public DojoLink(string address="",int port=Port)
        {
            this.port=port;direct=address;
            worker=new Thread(Run){IsBackground=true,Name="Dojo LAN"};worker.Start();
        }
        public bool Read(out string json) => input.TryDequeue(out json);
        public void Send(string json) { if(active!=null && output.Count<32) output.Enqueue(json); }
        public void Pose(string json) { latestPose=json; }
        public void SetHost(string address) { direct=address; try {active?.Close();} catch(SocketException) {} }
        public void Dispose()
        {
            stop=true;try{active?.Close();}catch(SocketException) {}
        }
        string Discover()
        {
            if(IPAddress.TryParse(direct,out var address) && address.AddressFamily==AddressFamily.InterNetwork) return address.ToString();
            using(var udp=new UdpClient(0))
            {
                udp.EnableBroadcast=true;udp.Client.ReceiveTimeout=850;
                udp.Send(Find,Find.Length,new IPEndPoint(IPAddress.Broadcast,port));
                var ep=new IPEndPoint(IPAddress.Any,0);var answer=udp.Receive(ref ep);
                return ep.Port==port && Encoding.ASCII.GetString(answer)=="DOJO/4 ROOM" ? ep.Address.ToString() : null;
            }
        }
        void Run()
        {
            while(!stop)
            {
                bool session=false;
                try
                {
                    string host=Discover();if(host==null) continue;
                    using(var peer=new TcpClient(AddressFamily.InterNetwork))
                    {
                        peer.NoDelay=true;peer.SendTimeout=1500;peer.ReceiveTimeout=2000;
                        var pending=peer.BeginConnect(host,port,null,null);
                        using(var wait=pending.AsyncWaitHandle) { if(!wait.WaitOne(1200)) throw new IOException("Timed out"); }
                        peer.EndConnect(pending);if(stop) return;
                        while(output.TryDequeue(out _)) {} latestPose=null;active=peer;session=true;
                        using(var stream=peer.GetStream())
                        using(var reader=new StreamReader(stream,new UTF8Encoding(false),false,2048,true))
                        using(var writer=new StreamWriter(stream,new UTF8Encoding(false),2048,true){AutoFlush=true,NewLine="\n"})
                        {
                            writer.WriteLine("{\"k\":\"hello\",\"v\":4}");
                            // A dedicated reader can drain all buffered lines; the writer never waits on a partial frame.
                            var rx=new Thread(()=>{
                                try {
                                    string line;
                                    while(!stop && (line=reader.ReadLine())!=null) {
                                        if(line.Length>65536 || input.Count>200) break;
                                        input.Enqueue(line);
                                    }
                                } catch(IOException) {} catch(ObjectDisposedException) {} catch(SocketException) {}
                                finally { peer.Close(); }
                            }) { IsBackground=true,Name="Dojo receive" };
                            rx.Start();
                            try {
                                while(!stop && peer.Client!=null && peer.Connected && rx.IsAlive)
                                {
                                    string pose=Interlocked.Exchange(ref latestPose,null);
                                    if(pose!=null) writer.WriteLine(pose);
                                    while(output.TryDequeue(out var message)) writer.WriteLine(message);
                                    Thread.Sleep(12);
                                }
                            } finally { peer.Close();rx.Join(800); }
                        }
                    }
                }
                catch(Exception) {}
                finally {active=null;if(session) input.Enqueue(Closed);}
                for(int i=0;i<10 && !stop;i++) Thread.Sleep(90);
            }
        }
    }
}