# Rebuild the dialogue frames in Assets/Sprite/UI/Story from the three source images in src
Add-Type -AssemblyName System.Drawing
Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition ([IO.File]::ReadAllText("$PSScriptRoot\fr.cs"))
$out = if ($args[0]) { $args[0] } else { "$PSScriptRoot\..\..\Assets\Sprite\UI\Story\" }
[Fr]::All("$PSScriptRoot\src\", $out)
