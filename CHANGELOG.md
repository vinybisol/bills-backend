# Changelog

All notable changes to this project will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Changed

- As origens permitidas por CORS passam a vir da configuração (`Cors:AllowedOrigins`); a API não envia mais `Access-Control-Allow-Credentials` (o frontend autentica por token Bearer, sem cookies).

### Fixed

- Respostas 401/403/429 e preflights do navegador passam a trazer os cabeçalhos de CORS, em vez de aparecerem no frontend como erro de CORS.
