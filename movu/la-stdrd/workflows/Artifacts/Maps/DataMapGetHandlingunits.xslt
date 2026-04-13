<?xml version="1.0" encoding="UTF-8"?>
<xsl:stylesheet version="1.0"
  xmlns:xsl="http://www.w3.org/1999/XSL/Transform"
  xmlns:ns0="urn:sap-com:document:sap:idoc:zsaldI01"
  exclude-result-prefixes="ns0">

  <xsl:output method="xml" indent="yes"/>


  <xsl:param name="currentDate" select="'00000000'"/>
  <xsl:param name="currentTime" select="'000000'"/>

  <xsl:template match="/root">
    <ns0:ZSALDI01>
      <IDOC>
        <xsl:for-each select="item">
          <ns0:ZZSALDI01>

            
            <xsl:variable name="sp" select="storageProfile"/>
            <xsl:variable name="stockId" select="normalize-space($sp/stockId)"/>

           
            <ns0:WERKS/>

            <ns0:LGORT/>

              <xsl:variable name="matnrRaw" select="substring-before(concat($stockId, '-'), '-')"/>
            <xsl:variable name="matnrLen" select="string-length($matnrRaw)"/>
            <xsl:variable name="zeros" select="'000000000000000000'"/> <!-- 18 zéros -->
            <ns0:MATNR>
              <xsl:choose>
                <xsl:when test="$matnrLen &gt; 0">
                  
                  <xsl:value-of
                    select="concat(substring($zeros, 1, 18 - $matnrLen), $matnrRaw)"/>
                </xsl:when>
                <xsl:otherwise>
                  <!-- si pas de MATNR, garder vide -->
                </xsl:otherwise>
              </xsl:choose>
            </ns0:MATNR>

            <!-- 4) CHARG : stockId -> split, prendre la dernière partie (après le 2e '-') -->
            <xsl:variable name="rest1" select="substring-after($stockId, '-')"/>
            <xsl:variable name="chargRaw" select="substring-after($rest1, '-')"/>
            <ns0:CHARG>
              <xsl:value-of select="$chargRaw"/>
            </ns0:CHARG>

            <!-- 5) LICHA : leave empty -->
            <ns0:LICHA/>

            <!-- 6) VFDAT : bestBefore (UTC) -> SAP date yyyymmdd -->
            <xsl:variable name="bestBefore" select="normalize-space($sp/bestBefore)"/>
            <ns0:VFDAT>
              <!-- "2026-04-02T08:40:34.059Z" -> "20260402" -->
              <xsl:if test="string-length($bestBefore) &gt;= 10">
                <xsl:value-of select="translate(substring($bestBefore, 1, 10), '-', '')"/>
              </xsl:if>
            </ns0:VFDAT>

            <!-- 7) EXIDV : id -->
            <ns0:EXIDV>
              <xsl:value-of select="id"/>
            </ns0:EXIDV>

            <!-- 8) CLABS, CINSM, SPEME selon quality -->
            <xsl:variable name="qty" select="$sp/quantity"/>
            <xsl:variable name="quality" select="normalize-space($sp/quality)"/>

            <!-- CLABS (Available Stock) -->
            <ns0:CLABS>
              <xsl:choose>
                <xsl:when test="$quality = 'A'">
                  <xsl:value-of select="$qty"/>
                </xsl:when>
                <xsl:otherwise>0</xsl:otherwise>
              </xsl:choose>
            </ns0:CLABS>

            <!-- CINSM (Quality Stock) -->
            <ns0:CINSM>
              <xsl:choose>
                <xsl:when test="$quality = 'Q'">
                  <xsl:value-of select="$qty"/>
                </xsl:when>
                <xsl:otherwise>0</xsl:otherwise>
              </xsl:choose>
            </ns0:CINSM>

            <!-- SPEME (Blocked Stock) -->
            <ns0:CSPEME>
              <xsl:choose>
                <xsl:when test="$quality = 'S'">
                  <xsl:value-of select="$qty"/>
                </xsl:when>
                <xsl:otherwise>0</xsl:otherwise>
              </xsl:choose>
            </ns0:CSPEME>

            <!-- 9) ALTME : partir de stockId, prendre la partie ALTME (entre les '-') -->
            <xsl:variable name="altmeRaw" select="substring-before($rest1, '-')"/>
            <ns0:ALTME>
              <xsl:value-of select="$altmeRaw"/>
            </ns0:ALTME>

            <!-- 10) ERDAT : current date (paramètre) yyyymmdd -->
            <ns0:ERDAT>
              <xsl:value-of select="$currentDate"/>
            </ns0:ERDAT>

            <!-- 11) ERZET : current time (paramètre) hhmmss -->
            <ns0:ERZET>
              <xsl:value-of select="$currentTime"/>
            </ns0:ERZET>

          </ns0:ZZSALDI01>
        </xsl:for-each>
      </IDOC>
    </ns0:ZSALDI01>
  </xsl:template>

  <!-- Fallback si la racine n'est pas exactement <root> -->
  <xsl:template match="/">
    <xsl:choose>
      <xsl:when test="root">
        <xsl:apply-templates select="root"/>
      </xsl:when>
      <xsl:otherwise>
        <!-- à adapter si ton convertisseur JSON->XML utilise une autre racine -->
        <ns0:ZSALDI01/>
      </xsl:otherwise>
    </xsl:choose>
  </xsl:template>

</xsl:stylesheet>