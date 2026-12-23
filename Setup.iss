#ifndef PayloadDir
#define PayloadDir "payload"
#endif
[Setup]
AppId=WebImmortalGuards-PC
AppName=Web Immortal Guards PC
AppVersion=0.3.0
DefaultDirName={localappdata}\Programs\WebImmortalGuards-PC
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
DisableProgramGroupPage=yes
OutputBaseFilename=WebImmortalGuards-PC-Setup-v0.3.0-win-x64
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
SetupIconFile=App.ico
UninstallDisplayIcon={app}\WebImmortalGuards-PC.exe

[Files]
Source: "{#PayloadDir}\WebImmortalGuards-PC.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "README.md"; DestDir: "{app}"; Flags: ignoreversion
Source: "DOTNET-*.txt"; DestDir: "{app}"; Flags: ignoreversion
Source: "UPSTREAM-NOTICE.txt"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{userprograms}\Web Immortal Guards PC"; Filename: "{app}\WebImmortalGuards-PC.exe"

[Run]
Filename: "{app}\WebImmortalGuards-PC.exe"; Description: "Launch Web Immortal Guards PC"; Flags: nowait postinstall skipifsilent unchecked
