using System.Text.Json;
using API_Sales_Mgmt_v2.Application.DTOs;

namespace API_Sales_Mgmt_v2.Application.Mapping;

public static class ModeloRequestMapper
{
    public static ModeloRequest Map(EquifaxResponse source)
    {
        var attributes = source.RespuestaInterconexion.Atributos;

        return new ModeloRequest
        {
            Dni = source.RespuestaInterconexion.InformacionPersonal.Documento,
            Variables = new Dictionary<string, JsonElement?>
            {
                ["variable_2_equifax"] = GetAttribute(attributes, "score_telco"),
                ["variable_3_equifax"] = GetAttribute(attributes, "score_final"),
                ["variable_4_rcc"] = GetAttribute(attributes, "ratio_ddtc_con_dtot_rcc_avg12"),
                ["variable_5_neg_rcc_decomicro_sicom"] = GetAttribute(attributes, "dtot_neg_max12"),
                ["variable_6_neg_rcc_decomicro_sicom"] = GetAttribute(attributes, "dtot_neg_max03"),
                ["variable_7_neg_decomicro_sicom"] = GetAttribute(attributes, "qent_sfnr_sum12"),
                ["variable_8_demografico"] = GetAttribute(attributes, "n_edad"),
                ["variable_9_neg_decomicro_sicom"] = GetAttribute(attributes, "qent_sfnr_max12"),
                ["variable_10_sis"] = GetAttribute(attributes, "meses_min_fec_sis"),
                ["variable_11_neg_decomicro_sicom"] = GetAttribute(attributes, "deuda_atraso_sfnr_max12"),
                ["variable_12_sicom"] = GetAttribute(attributes, "d07qdoc_sum12"),
                ["variable_13_Demografico"] = GetAttribute(attributes, "grupos_robustos_pobreza"),
                ["variable_14_sis"] = GetAttribute(attributes, "sis_des"),
                ["variable_15_equifax"] = GetAttribute(attributes, "ip3"),
                ["variable_16_rcc"] = GetAttribute(attributes, "ddtot_con_max12"),
                ["variable_17_geo"] = GetAttribute(attributes, "gasedu"),
                ["variable_18_demografico2"] = GetAttribute(attributes, "x_gradinstruccion"),
                ["variable_19_sunedu"] = GetAttribute(attributes, "asd_cnt_grdt_years"),
                ["variable_21_geo"] = GetAttribute(attributes, "gasbeb"),
                ["variable_22_sunat"] = GetAttribute(attributes, "d12iniact_meses", "dl2iniact_meses"),
                ["variable_24_equifax"] = GetAttribute(attributes, "segmento_riqueza"),
                ["variable_26_neg_decomicro_sunat"] = GetAttribute(attributes, "MTOT_NEGATIVO_TOTAL_SFNR"),
                ["variable_27_rcc"] = GetAttribute(attributes, "atr_rcc_avg12"),
                ["variable_30_rcc"] = GetAttribute(attributes, "ratio_dtot_rcc_avg09_12"),
                ["variable_31_rcc"] = GetAttribute(attributes, "ratio_dtot_rcc_avg03_12"),
                ["variable_32_rcc"] = GetAttribute(attributes, "ratio_num_empr_sum09_12"),
                ["variable_35_rcc"] = GetAttribute(attributes, "ratio_num_empr_sum03_12"),
                ["variable_36_geo"] = GetAttribute(attributes, "hog"),
                ["variable_37_sicom"] = GetAttribute(attributes, "ratio_d07qdoc_sum09_12"),
                ["variable_40_geo"] = GetAttribute(attributes, "pred"),
                ["ubigeo"] = JsonSerializer.SerializeToElement("150132"),
                ["Territorio"] = JsonSerializer.SerializeToElement("Vertical"),
                ["areaVenta"] = JsonSerializer.SerializeToElement("Multicanal")
            }
        };
    }

    private static JsonElement? GetAttribute(
        IReadOnlyDictionary<string, JsonElement> attributes,
        params string[] names)
    {
        foreach (var name in names)
        {
            if (attributes.TryGetValue(name, out var value))
            {
                return value.Clone();
            }
        }

        return null;
    }
}
