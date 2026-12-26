$ErrorActionPreference='Stop'
$root=Join-Path $PSScriptRoot 'Sora-Tests\input'
if(Test-Path -LiteralPath $root){throw 'Test input already exists. Use a fresh test directory.'}
function Write-Sample([string]$path,[string]$body){
 $dst=Join-Path $root $path
 [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($dst)) | Out-Null
 [IO.File]::WriteAllText($dst,$body)
}
function New-BoxBytes([string]$tag,[byte[]]$contents){
 [byte[]]$lengthBytes=[BitConverter]::GetBytes([int]($contents.Length+8))
 [array]::Reverse($lengthBytes)
 return [byte[]]($lengthBytes+[Text.Encoding]::ASCII.GetBytes($tag)+$contents)
}
function New-MovSample([string]$path,[string]$codec) {
 $data=New-BoxBytes $codec ([byte[]]::new(78))
 $data=New-BoxBytes 'stsd' ([byte[]]@(0,0,0,0,0,0,0,1)+$data)
 foreach($box in 'stbl','minf','mdia','trak','moov'){$data=New-BoxBytes $box $data}
 $mdat=New-BoxBytes 'mdat' ([Text.Encoding]::ASCII.GetBytes('not a codec: aprh'))
 Write-Sample $path ''
 [IO.File]::WriteAllBytes((Join-Path $root $path),[byte[]]($mdat+$data))
}
Write-Sample 'Sony\DCIM\100MSDCF\DSC00001.ARW' 'Sony ARW'
Write-Sample 'Sony\DCIM\100MSDCF\DSC00001.JPG' 'Sony JPEG'
Write-Sample 'Canon-R62\DCIM\100CANON\IMG_0001.CR3' 'Canon EOS R6 Mark II'
Write-Sample 'Canon-R62\DCIM\100CANON\IMG_0001.JPG' 'Canon JPEG'
Write-Sample 'Canon-R63\DCIM\101CANON\IMG_0001.CR3' 'Canon EOS R6 Mark III'
Write-Sample 'Canon-R63\DCIM\101CANON\IMG_0001.JPG' 'Canon JPEG'
Write-Sample 'Canon-R63\DCIM\101CANON\MVI_0201.CRM' 'Canon raw'
Write-Sample 'Canon-R5C\CONTENTS\CLIPS001\A001\A001.CRM' 'Canon EOS R5 C'
Write-Sample 'Canon-R5C\CONTENTS\CLIPS001\A001\A001.XML' '<raw/>'
Write-Sample 'Canon-R5C\CONTENTS\CLIPS001\A001\A001.JPG' 'Preview, not still'
Write-Sample 'Canon-C50\CONTENTS\CLIPS002\A002.CRM' 'Canon EOS C50'
Write-Sample 'Canon-C70\CONTENTS\CLIPS001\A003.MXF' 'Canon EOS C70'
Write-Sample 'Canon-C70\CONTENTS\CLIPS001\A003.XML' '<XF-AVC/>'
Write-Sample 'Canon-C70\CONTENTS\CLIPS001\A003.CIF' 'metadata'
Write-Sample 'Nikon-Z63\DCIM\100NZ6_3\DSC_0001.NEF' 'NIKON Z6_3'
Write-Sample 'Nikon-Z63\DCIM\100NZ6_3\DSC_0001.JPG' 'Nikon JPEG'
Write-Sample 'Nikon-Z8\DCIM\100NZ8\DSC_0003.NEV' 'NIKON Z 8'
Write-Sample 'Nikon-Z9\DCIM\100NZ9\DSC_0004.NEV' 'NIKON Z 9'
Write-Sample 'Nikon-ZR\DCIM\100NZR\A001_001.RDC\A001_001_001.R3D' 'NIKON Z R'
New-MovSample 'Nikon-Z63\DCIM\100NZ6_3\DSC_0002.MOV' 'aprn'
New-MovSample 'Nikon-Z8\DCIM\100NZ8\DSC_0003.MOV' 'apch'
New-MovSample 'Nikon-Z9\DCIM\100NZ9\DSC_0004.MOV' 'aprh'
New-MovSample 'Nikon-ZR\DCIM\100NZR\DSC_0041.MOV' 'hvc1'
New-MovSample 'Canon-R62\DCIM\100CANON\MVI_0001.MP4' 'avc1'
New-MovSample 'Sony\PRIVATE\M4ROOT\CLIP\C0001.MP4' 'hvc1'
Write-Sample 'Sony\PRIVATE\M4ROOT\CLIP\C0001M01.XML' '<test/>'
