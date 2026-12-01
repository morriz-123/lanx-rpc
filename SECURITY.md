# security

## how lanx stays safe

lanx rpc has no servers, no accounts and no logins, so theres nothing online to break into. the risks come from input, like a shared config, a link or an image someone gives you. so lanx is built in two parts:

- **backend** (`src/core`): talks to discord, saves your configs, downloads preview images, and has one gate (`Guard.cs`) that checks everything coming in
- **frontend** (`src/ui`): draws the window and handles clicks and typing. it never opens links or files on its own, it asks the backend

the gate makes sure that:

- text has no hidden control or direction-flipping characters (used to disguise names and links)
- app ids are digits only
- button links are real `https://` or `http://` web links. no files, programs or other protocols, and no `user:pass@` tricks
- images are `https://` links or plain asset names
- imported configs, share codes and config files are size-limited and cleaned field by field before use
- only lanx's own folder can be opened in explorer
- downloads are https only, size-limited and time out

lanx also only loads windows dlls from system32, so a fake dll dropped next to the exe (say in your downloads folder) wont get loaded.

## checking your download

every release lists the sha-256 fingerprint of `Lanx RPC.exe`. in powershell:

```powershell
Get-FileHash ".\Lanx RPC.exe" -Algorithm SHA256
```

if it doesnt match the release page, dont run it. only download lanx from this repositorys releases page.

## reporting a problem

found a security issue? please dont post it publicly. open a github security advisory on this repository (security tab, report a vulnerability) and well look at it.
