// Only used on ephemeral GitHub runners. One TCP connection to github.com.
// No application data, SSIDs, VPN clients or local network endpoints.
using System;
using System.Net;
using System.Net.Sockets;
class Probe {
 static int Main(string[] args){
  if(Environment.GetEnvironmentVariable("GITHUB_ACTIONS")!="true"||
     Environment.GetEnvironmentVariable("RUNNER_ENVIRONMENT")!="github-hosted"||args.Length!=1)return 3;
  try{
   using(var socket=new TcpClient(AddressFamily.InterNetwork)){
    var job=socket.BeginConnect(IPAddress.Parse(args[0]),443,null,null);
    if(!job.AsyncWaitHandle.WaitOne(8000))return 2;
    socket.EndConnect(job);
    return socket.Connected?0:4;
   }
  }catch(SocketException ex){return ex.NativeErrorCode;}
 }
}
