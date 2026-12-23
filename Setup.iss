#ifndef PayloadDir
#define PayloadDir "payload"
#endif
[Setup]
AppId=WebImmortalGuards-PC
AppName=Web Immortal Guards PC
AppVersion=0.3.2
DefaultDirName={localappdata}\Programs\WebImmortalGuards-PC
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
DisableProgramGroupPage=yes
OutputBaseFilename=WebImmortalGuards-PC-Setup-v0.3.2-win-x64
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
SetupIconFile=App.ico
UninstallDisplayIcon={app}\WebImmortalGuards-PC.exe

[Files]
Source: "{#PayloadDir}\WebImmortalGuards-PC.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "README.md"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#PayloadDir}\WebImmortalGuards-PC.dll"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#PayloadDir}\WebImmortalGuards-PC.deps.json"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#PayloadDir}\WebImmortalGuards-PC.runtimeconfig.json"; DestDir: "{app}"; Flags: ignoreversion
Source: "UPSTREAM-NOTICE.txt"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{userprograms}\Web Immortal Guards PC"; Filename: "{app}\WebImmortalGuards-PC.exe"

[Run]
Filename: "{app}\WebImmortalGuards-PC.exe"; Description: "Launch Web Immortal Guards PC"; Flags: nowait postinstall skipifsilent unchecked

[Code]
const
  RuntimeDownload = 'https://dotnet.microsoft.com/download/dotnet/8.0#windowsdesktop-8.0';

function HasRuntimeInView(RootKey: Integer; Framework: String): Boolean;
var
  Key, Version: String;
  Values: TArrayOfString;
  Index: Integer;
  Installed: Cardinal;
begin
  Result := False;
  Key := 'SOFTWARE\dotnet\Setup\InstalledVersions\x64\sharedfx\' + Framework;
  if not RegGetValueNames(RootKey, Key, Values) then
    Exit;

  for Index := 0 to GetArrayLength(Values) - 1 do
  begin
    Version := Values[Index];
    if (Copy(Version, 1, 4) = '8.0.') and
       (StrToIntDef(Copy(Version, 5, Length(Version)), -1) >= 0) and
       RegQueryDWordValue(RootKey, Key, Version, Installed) and (Installed <> 0) then
    begin
      Result := True;
      Exit;
    end;
  end;
end;

function HasRuntime(Framework: String): Boolean;
begin
  Result := HasRuntimeInView(HKLM32, Framework) or HasRuntimeInView(HKLM64, Framework);
end;

function InitializeSetup(): Boolean;
var
  ErrorCode: Integer;
begin
  Result := HasRuntime('Microsoft.WindowsDesktop.App') and HasRuntime('Microsoft.NETCore.App');
  if Result then
    Exit;

  Log('Microsoft .NET 8 Desktop Runtime (Windows x64) is required.');
  if WizardSilent then
    Exit;

  if MsgBox('Microsoft .NET 8 Desktop Runtime (Windows x64) is required.' + #13#10 +
    'Install it, then run this setup again. Open the official Microsoft download page now?',
    mbInformation, MB_YESNO) = IDYES then
  begin
    if not ShellExec('open', RuntimeDownload, '', '', SW_SHOWNORMAL, ewNoWait, ErrorCode) then
      MsgBox('Open this address in your browser:' + #13#10 + RuntimeDownload,
        mbInformation, MB_OK);
  end;
end;
