# EnderVault 📦

EnderVault is a simple CLI tool for managing Minecraft (Java Edition) worlds between the computers.

## Usage

Show the name, Minecraft version and path of a world:

```sh
endervault info "~/.minecraft/saves/MyWorld"
```

Sign in to Google Drive:

1. In [Google Cloud Console](https://console.cloud.google.com/) enable the Google Drive API
   and create an OAuth client ID of type "Desktop app".
2. Download its JSON key and pass it to the first login:

```sh
endervault login client_secret.json
```

The key and the sign-in tokens are saved unencrypted in your user configuration directory
(`~/.config/endervault` on Linux, `%APPDATA%\endervault` on Windows), so later `endervault login`
is enough. Google Drive is the default and currently the only cloud drive; it can also be
selected explicitly with `--provider googledrive`. EnderVault can access only the files it created on your Drive.

---
