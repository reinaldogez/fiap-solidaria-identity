using System.Reflection;

namespace Solidaria.Identity.UnitTests.Arquitetura;

public class DependenciasEntreCamadasTests
{
    [Fact]
    public void Domain_AssembliesReferenciados_SaoSoDaBibliotecaDoDotNet()
    {
        // O ASP.NET Core fica em outra pasta e os pacotes NuGet ficam na saída do teste.
        string pastaDaBiblioteca = Path.GetDirectoryName(typeof(object).Assembly.Location)!;

        AssemblyName[] referencias = Assembly
            .Load("Solidaria.Identity.Domain")
            .GetReferencedAssemblies();

        Assert.NotEmpty(referencias);
        Assert.All(referencias, referencia =>
            Assert.True(
                File.Exists(Path.Combine(pastaDaBiblioteca, $"{referencia.Name}.dll")),
                $"O Domain não pode referenciar {referencia.Name}."
            )
        );
    }
}
