; SPDX-License-Identifier: GPL-3.0-only
; Copyright (c) 2026 Lorea contributors
#define AppVersion "0.1.15"
[Setup]
AppId={{26C012DA-5431-49E7-9F30-C70390DFD7B1}
AppName=Lorea
AppVersion={#AppVersion}
AppPublisher=Lorea
DefaultDirName={localappdata}\Programs\Lorea
DefaultGroupName=Lorea
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir=dist\installer
OutputBaseFilename=Lorea-Setup
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
SetupIconFile=assets\lorea.ico
UninstallDisplayIcon={app}\Lorea.exe
ChangesAssociations=yes
CloseApplications=yes
RestartApplications=no
DisableProgramGroupPage=yes

[Languages]
Name: "spanish"; MessagesFile: "compiler:Languages\Spanish.isl"

[Tasks]
Name: "desktopicon"; Description: "Crear un acceso directo en el escritorio"; Flags: unchecked
Name: "svgthumbnails"; Description: "Mostrar miniaturas SVG en el Explorador (si no existe otro proveedor)"
Name: "heicthumbnails"; Description: "Mostrar miniaturas HEIC y HEIF en el Explorador (si no existe otro proveedor)"
Name: "heicthumbnails\preferlorea"; Description: "Usar Lorea si Windows no puede mostrar las miniaturas HEIC y HEIF"; Flags: unchecked

[Files]
Source: "LICENSE"; DestDir: "{app}"; DestName: "COPYING.txt"; Flags: ignoreversion
Source: "COPYRIGHT.md"; DestDir: "{app}"; Flags: ignoreversion
Source: "BRANDING.md"; DestDir: "{app}"; Flags: ignoreversion
Source: "THIRD_PARTY_NOTICES.md"; DestDir: "{app}"; Flags: ignoreversion
Source: "dist\source\Lorea-source.zip"; DestDir: "{app}\source"; Flags: ignoreversion
Source: "dist\Lorea-release.exe"; DestDir: "{app}"; DestName: "Lorea.exe"; Flags: ignoreversion
Source: "dist\Lorea-release.exe.config"; DestDir: "{app}"; DestName: "Lorea.exe.config"; Flags: ignoreversion
Source: "dist\Lorea.Thumbnails.dll"; DestDir: "{app}"; DestName: "Lorea.Thumbnails-{#AppVersion}.dll"; Flags: ignoreversion; Tasks: svgthumbnails or heicthumbnails
Source: "thumbnail-policy\policy.xml"; DestDir: "{app}\thumbnail-policy"; Flags: ignoreversion
Source: "dist\codecs\magick.exe"; DestDir: "{app}\codecs"; Flags: ignoreversion
Source: "dist\codecs\*.xml"; DestDir: "{app}\codecs"; Excludes: "delegates.xml"; Flags: ignoreversion
Source: "dist\codecs\*.icc"; DestDir: "{app}\codecs"; Flags: ignoreversion
Source: "dist\codecs\LICENSE.txt"; DestDir: "{app}\codecs"; Flags: ignoreversion
Source: "dist\codecs\NOTICE.txt"; DestDir: "{app}\codecs"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\Lorea"; Filename: "{app}\Lorea.exe"
Name: "{autodesktop}\Lorea"; Filename: "{app}\Lorea.exe"; Tasks: desktopicon

[InstallDelete]
Type: files; Name: "{app}\Piccasa.exe"
Type: files; Name: "{app}\codecs\delegates.xml"
Type: files; Name: "{autoprograms}\Piccasa.lnk"
Type: files; Name: "{autodesktop}\Piccasa.lnk"

[Registry]
Root: HKCU; Subkey: "Software\Classes\CLSID\{{D7903169-9D1C-4CB8-9CA1-884652133E71}"; ValueType: string; ValueData: "Lorea image thumbnails"; Flags: uninsdeletekey; Tasks: svgthumbnails or heicthumbnails
Root: HKCU; Subkey: "Software\Classes\CLSID\{{D7903169-9D1C-4CB8-9CA1-884652133E71}\InprocServer32"; ValueType: string; ValueData: "mscoree.dll"; Tasks: svgthumbnails or heicthumbnails
Root: HKCU; Subkey: "Software\Classes\CLSID\{{D7903169-9D1C-4CB8-9CA1-884652133E71}\InprocServer32"; ValueType: string; ValueName: "ThreadingModel"; ValueData: "Both"; Tasks: svgthumbnails or heicthumbnails
Root: HKCU; Subkey: "Software\Classes\CLSID\{{D7903169-9D1C-4CB8-9CA1-884652133E71}\InprocServer32"; ValueType: string; ValueName: "Class"; ValueData: "Piccasa.SvgThumbnails"; Tasks: svgthumbnails or heicthumbnails
Root: HKCU; Subkey: "Software\Classes\CLSID\{{D7903169-9D1C-4CB8-9CA1-884652133E71}\InprocServer32"; ValueType: string; ValueName: "Assembly"; ValueData: "Lorea.Thumbnails, Version={#AppVersion}.0, Culture=neutral, PublicKeyToken=null"; Tasks: svgthumbnails or heicthumbnails
Root: HKCU; Subkey: "Software\Classes\CLSID\{{D7903169-9D1C-4CB8-9CA1-884652133E71}\InprocServer32"; ValueType: string; ValueName: "RuntimeVersion"; ValueData: "v4.0.30319"; Tasks: svgthumbnails or heicthumbnails
Root: HKCU; Subkey: "Software\Classes\CLSID\{{D7903169-9D1C-4CB8-9CA1-884652133E71}\InprocServer32"; ValueType: string; ValueName: "CodeBase"; ValueData: "file:///{app}\Lorea.Thumbnails-{#AppVersion}.dll"; Tasks: svgthumbnails or heicthumbnails
Root: HKCU; Subkey: "Software\RegisteredApplications"; ValueName: "Piccasa"; Flags: deletevalue
Root: HKCU; Subkey: "Software\Classes\Applications\Piccasa.exe"; Flags: deletekey
; Preserve existing Windows defaults while letting the shell show an extension-based type.
Root: HKCU; Subkey: "Software\Classes\Piccasa.Image"; ValueType: string; ValueData: ""; Flags: uninsdeletekey
Root: HKCU; Subkey: "Software\Classes\Piccasa.Image\DefaultIcon"; ValueType: string; ValueData: "{app}\Lorea.exe,0"
Root: HKCU; Subkey: "Software\Classes\Piccasa.Image\shell\open\command"; ValueType: string; ValueData: """{app}\Lorea.exe"" ""%1"""
Root: HKCU; Subkey: "Software\Classes\Applications\Lorea.exe"; ValueType: string; ValueName: "FriendlyAppName"; ValueData: "Lorea"; Flags: uninsdeletekey
Root: HKCU; Subkey: "Software\Classes\Applications\Lorea.exe\shell\open\command"; ValueType: string; ValueData: """{app}\Lorea.exe"" ""%1"""
Root: HKCU; Subkey: "Software\Piccasa\Capabilities"; ValueType: string; ValueName: "ApplicationName"; ValueData: "Lorea"; Flags: uninsdeletekey
Root: HKCU; Subkey: "Software\Piccasa\Capabilities"; ValueType: string; ValueName: "ApplicationDescription"; ValueData: "Visor de imágenes local"
Root: HKCU; Subkey: "Software\Piccasa\Capabilities"; ValueType: string; ValueName: "ApplicationIcon"; ValueData: "{app}\Lorea.exe,0"
Root: HKCU; Subkey: "Software\RegisteredApplications"; ValueType: string; ValueName: "Lorea"; ValueData: "Software\Piccasa\Capabilities"; Flags: uninsdeletevalue
#include "tmp\associations.iss"

[Run]
Filename: "{app}\Lorea.exe"; Flags: nowait runasoriginaluser; Check: StartedFromUpdater
Filename: "{app}\Lorea.exe"; Description: "Abrir Lorea"; Flags: nowait postinstall skipifsilent unchecked; Check: IsRegularSetup
Filename: "ms-settings:defaultapps?registeredAppUser=Lorea"; Description: "Elegir Lorea como visor predeterminado en Windows"; Flags: shellexec postinstall skipifsilent; Check: IsRegularSetup

[Code]
const
  ThumbnailClass = '{D7903169-9D1C-4CB8-9CA1-884652133E71}';
  WindowsImageThumbnailClass = '{C7657C4A-9F68-40FA-A4DF-96BC08EB3551}';
  HandlerSuffix = '\shellex\{E357FCCD-A995-4576-B01F-234630154E96}';

procedure SHChangeNotify(EventID: Integer; Flags: Cardinal; Item1, Item2: Integer);
  external 'SHChangeNotify@shell32.dll stdcall';

function StartedFromUpdater: Boolean;
begin
  Result := ExpandConstant('{param:LOREAUPDATE|0}') = '1';
end;

function IsRegularSetup: Boolean;
begin
  Result := not StartedFromUpdater;
end;

function HasOtherProvider(Key: String; PreferLorea: Boolean): Boolean;
var Value: String;
begin
  Result := RegQueryStringValue(HKCR, Key + HandlerSuffix, '', Value) and
    (Value <> '') and (CompareText(Value, ThumbnailClass) <> 0) and
    (not PreferLorea or (CompareText(Value, WindowsImageThumbnailClass) <> 0));
end;

procedure RemoveOwnThumbnail(Extension: String);
var Value, Key: String;
begin
  Key := 'Software\Classes\' + Extension + HandlerSuffix;
  if RegQueryStringValue(HKCU, Key, '', Value) and (CompareText(Value, ThumbnailClass) = 0) then begin
    RegDeleteValue(HKCU, Key, '');
    RegDeleteKeyIfEmpty(HKCU, Key);
  end;
end;

procedure ConfigureThumbnail(Extension, Task: String);
var ProgID, UserProvider: String; Conflict, PreferLorea: Boolean;
begin
  if WizardIsTaskSelected(Task) then begin
    PreferLorea := (Task = 'heicthumbnails') and WizardIsTaskSelected('heicthumbnails\preferlorea');
    Conflict := HasOtherProvider(Extension, PreferLorea) or
      HasOtherProvider('SystemFileAssociations\' + Extension, PreferLorea);
    if RegQueryStringValue(HKCU, 'Software\Classes\' + Extension + HandlerSuffix, '', UserProvider) then
      Conflict := Conflict or ((UserProvider <> '') and (CompareText(UserProvider, ThumbnailClass) <> 0));
    if RegQueryStringValue(HKCR, Extension, '', ProgID) then Conflict := Conflict or HasOtherProvider(ProgID, PreferLorea);
    if RegQueryStringValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Explorer\FileExts\' + Extension + '\UserChoice', 'ProgId', ProgID) then
      Conflict := Conflict or HasOtherProvider(ProgID, PreferLorea);
    if not Conflict then
      RegWriteStringValue(HKCU, 'Software\Classes\' + Extension + HandlerSuffix, '', ThumbnailClass)
    else begin
      RemoveOwnThumbnail(Extension);
      Log(Extension + ' thumbnails: another provider exists; leaving it unchanged.');
    end;
  end else RemoveOwnThumbnail(Extension);
end;

function ReadThumbnailLibraryVersion(Name: String; var VersionMS, VersionLS: Cardinal): Boolean;
var Version, MajorText, MinorText, PatchText: String;
    Separator, Major, Minor, Patch: Integer;
begin
  Result := False;
  if (CompareText(Copy(Name, 1, Length('Lorea.Thumbnails-')), 'Lorea.Thumbnails-') <> 0) or
    (CompareText(ExtractFileExt(Name), '.dll') <> 0) then Exit;
  Version := Copy(Name, Length('Lorea.Thumbnails-') + 1,
    Length(Name) - Length('Lorea.Thumbnails-') - Length('.dll'));
  Separator := Pos('.', Version);
  if Separator = 0 then Exit;
  MajorText := Copy(Version, 1, Separator - 1);
  Delete(Version, 1, Separator);
  Separator := Pos('.', Version);
  if Separator = 0 then Exit;
  MinorText := Copy(Version, 1, Separator - 1);
  PatchText := Copy(Version, Separator + 1, Length(Version));
  Major := StrToIntDef(MajorText, -1);
  Minor := StrToIntDef(MinorText, -1);
  Patch := StrToIntDef(PatchText, -1);
  if (Major < 0) or (Major > 65535) or (Minor < 0) or (Minor > 65535) or
    (Patch < 0) or (Patch > 65535) then Exit;
  if (IntToStr(Major) <> MajorText) or (IntToStr(Minor) <> MinorText) or (IntToStr(Patch) <> PatchText) then Exit;
  VersionMS := (Cardinal(Major) shl 16) or Cardinal(Minor);
  VersionLS := Cardinal(Patch) shl 16;
  Result := True;
end;

procedure RemoveOwnedThumbnailClass;
var Key, RegisteredClass: String;
begin
  Key := 'Software\Classes\CLSID\' + ThumbnailClass;
  if RegQueryStringValue(HKCU, Key + '\InprocServer32', 'Class', RegisteredClass) and
    (CompareText(RegisteredClass, 'Piccasa.SvgThumbnails') = 0) then
    RegDeleteKeyIncludingSubkeys(HKCU, Key);
end;

procedure CleanOldThumbnailLibraries(Uninstalling: Boolean);
var LibraryFile: TFindRec; DirectoryPath: String;
    CurrentMS, CurrentLS, FileMS, FileLS: Cardinal;
begin
  DirectoryPath := ExpandConstant('{app}\');
  if not ReadThumbnailLibraryVersion('Lorea.Thumbnails-{#AppVersion}.dll', CurrentMS, CurrentLS) then Exit;
  if FindFirst(DirectoryPath + 'Lorea.Thumbnails-*.dll', LibraryFile) then begin
    try
      repeat
        if ((LibraryFile.Attributes and $410) = 0) and
          ReadThumbnailLibraryVersion(LibraryFile.Name, FileMS, FileLS) and
          ((FileMS < CurrentMS) or
            ((FileMS = CurrentMS) and ((FileLS < CurrentLS) or (Uninstalling and (FileLS = CurrentLS))))) then
          if not DeleteFile(DirectoryPath + LibraryFile.Name) then
            Log('Could not remove an old thumbnail library: ' + LibraryFile.Name);
      until not FindNext(LibraryFile);
    finally
      FindClose(LibraryFile);
    end;
  end;
end;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  if CurStep = ssPostInstall then begin
    ConfigureThumbnail('.svg', 'svgthumbnails');
    ConfigureThumbnail('.heic', 'heicthumbnails');
    ConfigureThumbnail('.heif', 'heicthumbnails');
    if not WizardIsTaskSelected('svgthumbnails') and not WizardIsTaskSelected('heicthumbnails') then
      RemoveOwnedThumbnailClass;
    CleanOldThumbnailLibraries(False);
    SHChangeNotify($08000000, 0, 0, 0);
  end;
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if CurUninstallStep = usUninstall then begin
    RemoveOwnThumbnail('.svg');
    RemoveOwnThumbnail('.heic');
    RemoveOwnThumbnail('.heif');
    RemoveOwnedThumbnailClass;
    SHChangeNotify($08000000, 0, 0, 0);
  end else if CurUninstallStep = usPostUninstall then CleanOldThumbnailLibraries(True);
end;
