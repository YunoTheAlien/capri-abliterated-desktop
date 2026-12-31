using System.Net;
using System.Net.NetworkInformation;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;

namespace BlockPlacer.Gameplay;

internal sealed class LanTicket(IPEndPoint address,byte[] fingerprint,byte[] key)
{
    internal const string Prefix="BP1/";
    internal const int KeySize=32;
    internal string Code=>Prefix+address+"/"+Convert.ToHexString(fingerprint)+"/"+Convert.ToHexString(key);
    internal bool Accepts(ReadOnlySpan<byte> ticket)=>CryptographicOperations.FixedTimeEquals(ticket,key);

    internal static bool Private(IPAddress ip){
        if(ip.AddressFamily!=AddressFamily.InterNetwork)return false;
        var b=ip.GetAddressBytes();
        return b[0]==10 || b[0]==172 && b[1] is >=16 and <=31 || b[0]==192 && b[1]==168;
    }
    internal static LanTicket Parse(string code){
        if(code.Length<=160 && code.Split('/') is ["BP1",var endpoint,{Length:64} pin,{Length:64} secret] &&
            IPEndPoint.TryParse(endpoint,out var target) && target.ToString()==endpoint && target.Port>0 &&
            (Private(target.Address) || target.Address.Equals(IPAddress.Loopback)))
            return new(target,Convert.FromHexString(pin),Convert.FromHexString(secret));
        throw new FormatException("Invalid Riverside LAN invitation");
    }

    internal async Task<Stream> Connect(CancellationToken cancel){
        var client=new TcpClient(AddressFamily.InterNetwork){NoDelay=true};
        SslStream? wire=null;
        try{
            await client.ConnectAsync(address,cancel);
            wire=new SslStream(client.GetStream(),false);
            await wire.AuthenticateAsClientAsync(new SslClientAuthenticationOptions{
                TargetHost=address.Address.ToString(),
                AllowRenegotiation=false,AllowTlsResume=false,
                CertificateChainPolicy=new X509ChainPolicy{DisableCertificateDownloads=true,RevocationMode=X509RevocationMode.NoCheck},
                // Trust exactly the certificate in this invitation. Never install it as a system root.
                RemoteCertificateValidationCallback=(_,cert,_,errors)=>cert!=null &&
                    (errors & ~SslPolicyErrors.RemoteCertificateChainErrors)==0 &&
                    CryptographicOperations.FixedTimeEquals(cert.GetCertHash(HashAlgorithmName.SHA256),fingerprint)
            },cancel);
            await wire.WriteAsync(key,cancel);
            return wire;
        }catch{
            wire?.Dispose();client.Dispose();throw;
        }
    }
}

public sealed partial class RiversideHost
{
    readonly SemaphoreSlim guestSeat=new(1,1);
    readonly object networkGate=new();
    LanSession? network;
    Task closing=Task.CompletedTask;
    public static IEnumerable<IPAddress> LanAddresses()=>NetworkInterface.GetAllNetworkInterfaces()
        .Where(n=>n.OperationalStatus==OperationalStatus.Up && n.NetworkInterfaceType!=NetworkInterfaceType.Loopback)
        .SelectMany(n=>n.GetIPProperties().UnicastAddresses.Select(a=>a.Address)).Where(LanTicket.Private).Distinct();
    public RiversideInvite? LanInvitation {get{lock(networkGate)return network?.Invitation;}}
    public RiversideInvite OpenLan(IPAddress address){
        if(!address.Equals(IPAddress.Loopback) && !LanAddresses().Contains(address))
            throw new ArgumentException("Choose a local private IPv4 address",nameof(address));
        lock(networkGate){
            ObjectDisposedException.ThrowIf(stop.IsCancellationRequested,this);
            if(network!=null || !closing.IsCompleted)throw new InvalidOperationException("Close LAN play first");
            network=new(this,address);
            return network.Invitation;
        }
    }
    public Task CloseLan(){
        lock(networkGate){
            if(network==null)return closing;
            var current=network;network=null;
            return closing=current.Close();
        }
    }

    // Both transports share exactly one guest slot. Give the previous
    // connection a moment to release it when a guest reconnects.
    async Task ServeGuest(Stream stream,CancellationToken cancel,object? connection=null){
        if(!await guestSeat.WaitAsync(400,cancel))return;
        try{await room.ServePlay(stream,1,cancel,connection);}
        finally{guestSeat.Release();}
    }

    sealed class LanSession
    {
        readonly RiversideHost host;
        readonly TcpListener listener;
        readonly CancellationTokenSource life;
        readonly X509Certificate2 certificate;
        readonly SslStreamCertificateContext context;
        readonly Task[] workers;
        internal readonly RiversideInvite Invitation;
        internal LanSession(RiversideHost owner,IPAddress address){
            host=owner;
            listener=new(address,0){ExclusiveAddressUse=true};
            life=CancellationTokenSource.CreateLinkedTokenSource(host.stop.Token);
            try{
                certificate=Identity(address);
                context=SslStreamCertificateContext.Create(certificate,null,offline:true);
                listener.Start(4);
                Invitation=new(new LanTicket((IPEndPoint)listener.LocalEndpoint,
                    certificate.GetCertHash(HashAlgorithmName.SHA256),RandomNumberGenerator.GetBytes(LanTicket.KeySize)));
                workers=[Accept(),Accept(),Accept()];
            }catch{
                listener.Stop();life.Dispose();certificate?.Dispose();throw;
            }
        }
        static X509Certificate2 Identity(IPAddress address){
            using var key=ECDsa.Create(ECCurve.NamedCurves.nistP256);
            var request=new CertificateRequest("CN=BlockPlacer",key,HashAlgorithmName.SHA256);
            var name=new SubjectAlternativeNameBuilder();name.AddIpAddress(address);
            request.CertificateExtensions.Add(name.Build());
            request.CertificateExtensions.Add(new X509BasicConstraintsExtension(false,false,0,true));
            request.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature,true));
            request.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension(new OidCollection{new("1.3.6.1.5.5.7.3.1")},false));
            var now=DateTimeOffset.UtcNow;
            using var generated=request.CreateSelfSigned(now.AddMinutes(-5),now.AddDays(7));
            // Windows Schannel needs a key container for the server credential.
            // Import without PersistKeySet and release it with the session.
            var pfx=generated.Export(X509ContentType.Pkcs12);
            try{return X509CertificateLoader.LoadPkcs12(pfx,null);}
            finally{CryptographicOperations.ZeroMemory(pfx);}
        }
        async Task Accept(){
            var cancel=life.Token;
            while(!cancel.IsCancellationRequested){
                try{
                    using var client=await listener.AcceptTcpClientAsync(cancel).ConfigureAwait(false);
                    if(client.Client.RemoteEndPoint is not IPEndPoint remote ||
                       !LanTicket.Private(remote.Address) && !remote.Address.Equals(IPAddress.Loopback))continue;
                    client.NoDelay=true;
                    using var wire=new SslStream(client.GetStream(),false);
                    using(var hello=CancellationTokenSource.CreateLinkedTokenSource(cancel)){
                        hello.CancelAfter(TimeSpan.FromSeconds(4));
                        await wire.AuthenticateAsServerAsync(new SslServerAuthenticationOptions{
                            ServerCertificateContext=context,AllowRenegotiation=false,AllowTlsResume=false
                        },hello.Token);
                        var ticket=new byte[LanTicket.KeySize];
                        await wire.ReadExactlyAsync(ticket,hello.Token);
                        if(!Invitation.Network!.Accepts(ticket))continue;
                    }
                    await host.ServeGuest(wire,cancel);
                }catch(Exception e) when(e is IOException or SocketException or AuthenticationException or
                    InvalidDataException or JsonException or OperationCanceledException or ObjectDisposedException){
                    if(cancel.IsCancellationRequested)return;
                    await Task.Delay(50);
                }
            }
        }
        internal async Task Close(){
            await life.CancelAsync();
            listener.Stop();
            try{await Task.WhenAll(workers);}
            finally{certificate.Dispose();life.Dispose();}
        }
    }
}
