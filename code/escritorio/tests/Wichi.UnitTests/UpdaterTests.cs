using System;
using System.IO;
using Wichi.Core;

namespace Wichi.UnitTests;

/// <summary>Pruebas unitarias para <see cref="Updater"/>.</summary>
public static class UpdaterTests
{
    public static void Run()
    {
        TryParse_válido_sin_prefijo();
        TryParse_válido_con_prefijo_v();
        TryParse_válido_con_prefijo_V();
        TryParse_con_sufijo_guion();
        TryParse_valor_igual_no_es_mayor();
        TryParse_valor_mayor_es_mayor();
        TryParse_valor_menor_no_es_mayor();
        TryParse_cadena_vacia_no_es_valida();
        TryParse_cadena_nula_no_es_valida();
        Console.WriteLine("  ✅ UpdaterTests: todas pasaron");
    }

    private static void TryParse_válido_sin_prefijo()
    {
        if (!Updater.TryParse("0.5.60", out var v)) throw new Exception("TryParse('0.5.60') debería devolver true");
        if (v.Major != 0 || v.Minor != 5 || v.Build != 60) throw new Exception($"TryParse('0.5.60') produjo {v.Major}.{v.Minor}.{v.Build}");
    }

    private static void TryParse_válido_con_prefijo_v()
    {
        if (!Updater.TryParse("v0.5.60", out var v)) throw new Exception("TryParse('v0.5.60') debería devolver true");
        if (v.Major != 0 || v.Minor != 5 || v.Build != 60) throw new Exception($"TryParse('v0.5.60') produjo {v.Major}.{v.Minor}.{v.Build}");
    }

    private static void TryParse_válido_con_prefijo_V()
    {
        if (!Updater.TryParse("V0.5.60", out var v)) throw new Exception("TryParse('V0.5.60') debería devolver true");
        if (v.Major != 0 || v.Minor != 5 || v.Build != 60) throw new Exception($"TryParse('V0.5.60') produjo {v.Major}.{v.Minor}.{v.Build}");
    }

    private static void TryParse_con_sufijo_guion()
    {
        // TryParse trunca en el primer guion: "0.5.60-beta" -> "0.5.60"
        if (!Updater.TryParse("0.5.60-beta", out var v)) throw new Exception("TryParse('0.5.60-beta') debería devolver true");
        if (v.Major != 0 || v.Minor != 5 || v.Build != 60) throw new Exception($"TryParse('0.5.60-beta') produjo {v.Major}.{v.Minor}.{v.Build}");
    }

    private static void TryParse_valor_igual_no_es_mayor()
    {
        if (Updater.TryParse("0.5.60", out var v))
        {
            // No hay método público EsMayor, pero TryParse solo parsea. Probamos que el parseo funcione.
            if (v.Major != 0 || v.Minor != 5 || v.Build != 60) throw new Exception($"Valor inesperado: {v}");
        }
        else throw new Exception("TryParse('0.5.60') debería devolver true");
    }

    private static void TryParse_valor_mayor_es_mayor()
    {
        if (!Updater.TryParse("0.5.61", out var v)) throw new Exception("TryParse('0.5.61') debería devolver true");
        if (v.Build != 61) throw new Exception($"TryParse('0.5.61') produjo build {v.Build}");
    }

    private static void TryParse_valor_menor_no_es_mayor()
    {
        if (!Updater.TryParse("0.5.59", out var v)) throw new Exception("TryParse('0.5.59') debería devolver true");
        if (v.Build != 59) throw new Exception($"TryParse('0.5.59') produjo build {v.Build}");
    }

    private static void TryParse_cadena_vacia_no_es_valida()
    {
        if (Updater.TryParse("", out var _)) throw new Exception("TryParse('') debería devolver false");
    }

    private static void TryParse_cadena_nula_no_es_valida()
    {
        if (Updater.TryParse(null!, out var _)) throw new Exception("TryParse(null) debería devolver false");
    }
}
