# Gestão de Stocks API — Loja & Atelier

API RESTful desenvolvida em ASP.NET Core (.NET 10) com Entity Framework Core e PostgreSQL para gestão de inventário, custos compostos (aquisição + personalização), vendas por canal (retalho e grosso) e reposições de stock.

## Estrutura da Entrega

- GestaoStocksLojaApi/ — Projeto principal da Web API e painel operacional `wwwroot/index.html`.
- GestaoStocksLojaApi.Tests/ — Projeto de testes unitários com xUnit e EF Core InMemory (7 testes).
- GestaoStocksLojaSolucao.slnx — Ficheiro de solução que agrupa ambos os projetos.
- GestaoStocksLojaApi/docs/ — Relatório técnico em PDF, diagrama ERD, backup SQL (backup_gestao_stocks_loja.sql) e capturas de validação.

## Como Executar

1. Restaurar a base de dados PostgreSQL:
   psql -h localhost -U postgres -c "CREATE DATABASE gestao_stocks_loja;"
   psql -h localhost -U postgres -d gestao_stocks_loja -f GestaoStocksLojaApi/docs/backup_gestao_stocks_loja.sql

2. Executar os testes unitários:
   dotnet test GestaoStocksLojaSolucao.slnx

3. Iniciar a API:
   cd GestaoStocksLojaApi
   dotnet run
   - Painel Web: <http://localhost:5194/>
   - Swagger UI: <http://localhost:5194/swagger>
