# Enseña en GitHub, sin abrir el registro, qué tests han fallado y por qué: una anotación por test (GitHub muestra 10
# como mucho) y la lista entera en el resumen. Uso: perl pruebas-fallidas.pl resultados-tests/*.trx
use strict;
use warnings;

my %entidad = (lt => '<', gt => '>', quot => '"', apos => "'", amp => '&');
sub texto {
    my ($t) = @_;
    $t =~ s/&(?:#x([0-9a-fA-F]+)|#([0-9]+)|(\w+));/defined $1 ? chr hex $1 : defined $2 ? chr $2 : $entidad{$3} \/\/ ''/ge;
    $t =~ s/\r//g;
    return $t;
}

my @fallos;
for my $fichero (@ARGV) {
    open my $f, '<:encoding(UTF-8)', $fichero or next;
    my $xml = do { local $/; <$f> };
    while ($xml =~ m{<UnitTestResult\b([^>]*\boutcome="Failed"[^>]*)>(.*?)</UnitTestResult>}gs) {
        my ($atributos, $cuerpo) = ($1, $2);
        my ($nombre) = $atributos =~ /\btestName="([^"]*)"/;
        my ($mensaje) = $cuerpo =~ m{<Message>(.*?)</Message>}s;
        my ($traza) = $cuerpo =~ m{<StackTrace>(.*?)</StackTrace>}s;
        my ($linea) = texto($traza // '') =~ /(\w+\.cs:line \d+)/;
        push @fallos, [texto($nombre // '?'), substr(texto($mensaje // 'Sin mensaje'), 0, 1500) . ($linea ? "\n$linea" : '')];
    }
}

binmode STDOUT, ':encoding(UTF-8)';
for my $fallo (@fallos) {
    my ($nombre, $mensaje) = @$fallo;
    (my $corto = $nombre) =~ s/^FEP\.//;
    s/%/%25/g, s/\n/%0A/g for $corto, $mensaje;
    s/:/%3A/g, s/,/%2C/g for $corto;
    print "::error title=$corto\::$mensaje\n";
}

if (@fallos && $ENV{GITHUB_STEP_SUMMARY}) {
    open my $r, '>>:encoding(UTF-8)', $ENV{GITHUB_STEP_SUMMARY} or die $!;
    print $r "## Tests que han fallado: ${\ scalar @fallos}\n\n";
    print $r "### $_->[0]\n\n````\n$_->[1]\n````\n\n" for @fallos;
}
