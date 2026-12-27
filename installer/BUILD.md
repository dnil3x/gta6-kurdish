# Building the installer

`Setup.cs` is a single-file C# (.NET Framework 4) WinForms program. `release.py` builds `payload.zip` (translated tables, tools, plugins), compiles the EXE with `csc.exe` and writes `latest.json`.

The payload is made from files on the maintainer's PC (the translated game tables, `vicerpf.exe`, plugins), so only the installer is rebuilt from this repository. Compile check: see `.github/workflows/attest.yml`.

```
csc -target:winexe -win32icon:app.ico -out:GTA6-Kurdish-Setup.exe ^
    -resource:payload.zip,payload.zip -resource:logo.png,logo.png -resource:egg.gif,egg.gif -resource:version.txt,version.txt ^
    -r:System.IO.Compression.FileSystem.dll -r:System.IO.Compression.dll -r:System.Windows.Forms.dll -r:System.Drawing.dll -r:Microsoft.VisualBasic.dll Setup.cs
```
