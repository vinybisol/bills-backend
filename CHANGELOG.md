# Changelog

All notable changes to this project will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

## [0.3.0] - 2026-12-31

### Changed

- `GET /api/v1/bills/shared` passa a receber o token do link compartilhado pelo header `X-Share-Token`, em vez da query string `token`; a query string deixou de ser aceita (**breaking**, exige implantar junto o release do frontend com os links de compartilhamento baseados em fragmento de URL).

### Security

- Connection strings no formato chave-valor passam a ter `SSL Mode=Require` reforçado automaticamente, a menos que `SSL Mode` já esteja definido explicitamente como `Disable`.
- O token do link compartilhado deixa de aparecer na URL das requisições e, por consequência, em logs.

## [0.2.2] - 2026-12-20

### Changed

- Atualizações internas na publicação de imagens, migrations e deploy no Google Cloud.

## [0.2.1] - 2026-11-30

### Changed

- O cabeçalho `Strict-Transport-Security` passa de `max-age=300` (5 minutos) para `max-age=31536000` (1 ano), mantendo `includeSubDomains` e sem `preload`. Navegadores que acessarem a API por HTTPS passam a recusar HTTP para o domínio durante esse período.

## [0.2.0] - 2026-11-30

### Added

- `GET /api/v1/health/live` informa a versão em execução no campo `version` (ex.: `0.2.0+e4f5a6b`).
- Respostas HTTPS passam a trazer o cabeçalho `Strict-Transport-Security` (HSTS) fora de Development, inclusive quando o TLS é terminado pelo Azure App Service (`X-Forwarded-Proto`).

## [0.1.1] - 2026-11-28

### Fixed

- `GET /api/v1/bills/shared`: token malformado ou com assinatura inválida passa a retornar 400 (`Error.Validation`) e token expirado 403 (`Error.Forbidden`), em vez de 500.

## [0.1.0] - 2026-11-28

### Changed

- As origens permitidas por CORS passam a vir da configuração (`Cors:AllowedOrigins`); a API não envia mais `Access-Control-Allow-Credentials` (o frontend autentica por token Bearer, sem cookies).

### Fixed

- Respostas 401/403/429 e preflights do navegador passam a trazer os cabeçalhos de CORS, em vez de aparecerem no frontend como erro de CORS.

[Unreleased]: https://github.com/vinybisol/bills-backend/compare/v0.3.0...HEAD
[0.3.0]: https://github.com/vinybisol/bills-backend/compare/v0.2.2...v0.3.0
[0.2.2]: https://github.com/vinybisol/bills-backend/compare/v0.2.1...v0.2.2
[0.2.1]: https://github.com/vinybisol/bills-backend/compare/v0.2.0...v0.2.1
[0.2.0]: https://github.com/vinybisol/bills-backend/compare/v0.1.1...v0.2.0
[0.1.1]: https://github.com/vinybisol/bills-backend/compare/v0.1.0...v0.1.1
[0.1.0]: https://github.com/vinybisol/bills-backend/releases/tag/v0.1.0
