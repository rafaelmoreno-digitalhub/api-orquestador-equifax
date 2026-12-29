# API-Sales-Mgmt-v2

## Consulta Equifax

El endpoint `POST /api/v1/ApiSalesMgmtV2/consulta-Equifax` recibe:

```json
{
  "documento": "4660138",
  "tipodocumento": "1"
}
```

Configura `ExternalServices:Equifax:BaseUrl` y `ExternalServices:Equifax:Endpoint`
con la URL base y la ruta POST de la API externa. Si no están configuradas, el
endpoint responde `503 Service Unavailable`; si Equifax no devuelve contenido,
responde `502 Bad Gateway`.

## Consulta del modelo

El endpoint `POST /api/v1/ApiSalesMgmtV2/consulta-modelo` recibe el response
Equifax y mapea sus atributos al request configurado para el modelo. Los campos
`ubigeo`, `Territorio` y `areaVenta`, que no están en el mapeo compartido, se
envían como `null`. La respuesta externa se reduce a:

```json
{
  "decision": "oferta_Medio"
}
```

Configura `ExternalServices:Modelo:BaseUrl` y `ExternalServices:Modelo:Endpoint`
con la URL base y la ruta POST de la API externa.

