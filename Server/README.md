# Sharing server

Passes each player's health to the others who send the same room (same code, same game server). It keeps
everything in memory, forgets a silent player after 5 s and logs nothing about players.

It is **open to anyone** unless you give it a password: people only see those with the same room code in the
same game server. Each address is limited to 250 requests per 10 s and 8 players at once (IPv6 is counted by
/64 block), and the service file caps the memory and processor it may use. With a password, 10 wrong tries block
an address for a minute.

It listens on `127.0.0.1:5230` only. A Cloudflare tunnel on the same VPS gives it a public https address, so the
VPS's own IP address is never given out and no port has to be opened.

## Install on Ubuntu or Debian

1. On your PC, in the project folder, build one self-contained Linux program (the VPS needs no .NET):

```powershell
dotnet publish Server -c Release -r linux-x64 --self-contained -p:PublishSingleFile=true -o "$env:TEMP\roguetoolbox-server"
```

2. Copy it and the service file to the VPS (`user` and `vps` are yours):

```powershell
scp "$env:TEMP\roguetoolbox-server\RogueToolbox.Server" Server\roguetoolbox.service user@vps:
```

3. On the VPS:

```bash
sudo install -D -m 755 RogueToolbox.Server /opt/roguetoolbox/RogueToolbox.Server
sudo cp roguetoolbox.service /etc/systemd/system/
sudo systemctl daemon-reload
sudo systemctl enable --now roguetoolbox
curl http://127.0.0.1:5230/             # answers "Rogue Toolbox sharing server"
```

4. The tunnel. In the Cloudflare dashboard (Zero Trust > Networks > Tunnels) create a tunnel, run the install
   command it shows on the VPS, and add a public hostname, for example `hp.yourdomain.com`, with the service
   `http://localhost:5230`.

5. In the app, give `https://hp.yourdomain.com`.

**For a private server**, put one line, `ROGUETOOLBOX_PASSWORD=<at least 8 characters>`, in `/etc/roguetoolbox.env`
(readable by root only: `sudo install -m 600 /dev/null /etc/roguetoolbox.env`, then edit it), restart the service
and give the password in the app too.

To update, repeat steps 1 and 2, then run the first two commands of step 3 again, `sudo systemctl daemon-reload`
and `sudo systemctl restart roguetoolbox`. The password and the tunnel token stay on the VPS: never put them in the repository.

**A server set up under the old name:** install it as above, then stop the old service with
`sudo systemctl disable --now roguehelper`. If it had a password, move `/etc/roguehelper.env` to
`/etc/roguetoolbox.env` before starting the new one, or it will be open to anyone.

