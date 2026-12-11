namespace GestaoStocksLojaApi.Models.Enums;

public enum TipoVenda
{
    Retalho = 1,
    Grosso = 2
}

public enum PerfilUtilizador
{
    Admin = 1,
    Funcionario = 2,
    Cliente = 3
}

public enum EstadoEncomenda
{
    AguardaSinal50 = 1,            // Cliente pediu; stock ficou reservado por 48h
    SinalPagoAguardaValidacao = 2, // Cliente já pagou MB WAY; aguarda confirmação tua/funcionária
    ValidadaEmProducao = 3,        // Confirmado; pode avançar para gravação/sublimação/DTF
    EnviadaConcluida = 4,          // Restante pago e encomenda enviada
    ExpiradaStockReposto = 5,      // Passaram 48h sem validação; stock devolvido à loja
    CanceladaManualmente = 6       // Anulada manualmente pela equipa
}