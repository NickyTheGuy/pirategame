Add-Type -AssemblyName System.Drawing
$names='Cay','Rainshade','Headland','Greenheart','Gully','Squall','Lantern','Cove','Highwood','Saltbend'
$cm=11.6,10.3,7.3,15.2,6.2,9.6,12.7,8.4,16.4,6.9
$font=[Drawing.Font]::new("Segoe UI",15,[Drawing.FontStyle]::Bold)
$sub=[Drawing.Font]::new("Segoe UI",12)
$ink=[Drawing.SolidBrush]::new([Drawing.ColorTranslator]::FromHtml("#193937"))
foreach($total in @(10)){
    $b=[Drawing.Bitmap]::new(1800,([math]::Ceiling($total/5)*354))
    $g=[Drawing.Graphics]::FromImage($b)
    $g.Clear([Drawing.ColorTranslator]::FromHtml("#F9F6EE"))
    $g.InterpolationMode=[Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $g.TextRenderingHint=[Drawing.Text.TextRenderingHint]::AntiAliasGridFit
    for($i=0;$i -lt $total;$i++){
        $x=($i%5)*360;$y=[math]::Floor($i/5)*354
        $im=[Drawing.Image]::FromFile("$PSScriptRoot/Catalog/$($names[$i]).png")
        $g.DrawImage($im,$x+6,$y+6,348,277)
        $im.Dispose()
        $label=$names[$i] -creplace '([a-z])([A-Z])','$1 $2'
        $g.DrawString($label,$font,$ink,$x+15,$y+295)
        $g.DrawString("$($cm[$i]) m",$sub,$ink,$x+270,$y+299)
    }
    $b.Save("$PSScriptRoot/Hardwoods$total.png");$g.Dispose();$b.Dispose()
}
$font.Dispose();$sub.Dispose();$ink.Dispose()
