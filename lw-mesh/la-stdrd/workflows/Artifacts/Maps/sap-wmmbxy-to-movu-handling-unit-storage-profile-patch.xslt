<xsl:stylesheet
  xmlns:xs="http://www.w3.org/2001/XMLSchema"
  xmlns:xsl="http://www.w3.org/1999/XSL/Transform"
  xmlns:math="http://www.w3.org/2005/xpath-functions/math"
  xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance"
  xmlns:dm="http://azure.workflow.datamapper"
  xmlns:ef="http://azure.workflow.datamapper.extensions"
  xmlns="http://www.w3.org/2005/xpath-functions"
  exclude-result-prefixes="xsl xs math dm ef"
  version="3.0"
  expand-text="yes">

  <xsl:output indent="yes" media-type="text/json" method="text" omit-xml-declaration="yes"/>

  <!-- Entry point: build an XPath JSON XML tree (map/array/string/number/boolean/null),
       then convert it to JSON text -->
  <xsl:template match="/">
    <xsl:variable name="xmloutput" as="element()">
      <xsl:apply-templates select="." mode="azure.workflow.datamapper"/>
    </xsl:variable>
    <xsl:value-of select="xml-to-json($xmloutput, map{'indent': true()})"/>
  </xsl:template>

  <xsl:template match="/" mode="azure.workflow.datamapper">
    <!-- Pick the first E1MBXYI segment where SHKZG = 'S' -->
    <xsl:variable name="seg" select="/WMMBXY/E1MBXYI[normalize-space(SHKZG) = 'S'][1]"/>

    <map>
      <!-- quality rule:
           - empty INSMK => 'A'
           - INSMK = 'X' => 'Q'
           - else => 'S' (confirm if needed) -->
      <string key="quality">
        <xsl:choose>
          <xsl:when test="empty($seg) or normalize-space($seg/INSMK) = ''">A</xsl:when>
          <xsl:when test="normalize-space($seg/INSMK) = 'X'">Q</xsl:when>
          <xsl:otherwise>S</xsl:otherwise>
        </xsl:choose>
      </string>

      <!-- bestBefore rule from VFDAT (YYYYMMDD):
           - if 00000000 or empty => null
           - else => yyyy-mm-ddT00:00:00Z -->
      <xsl:choose>
        <xsl:when test="empty($seg) or normalize-space($seg/VFDAT) = '' or normalize-space($seg/VFDAT) = '00000000'">
          <null key="bestBefore"/>
        </xsl:when>
        <xsl:otherwise>
          <string key="bestBefore">
            <xsl:variable name="v" select="normalize-space($seg/VFDAT)"/>
            <xsl:sequence select="substring($v, 1, 4) || '-' || substring($v, 5, 2) || '-' || substring($v, 7, 2) || 'T00:00:00Z'"/>
          </string>
        </xsl:otherwise>
      </xsl:choose>

      <!-- NOTE: The following fields exist in the swagger but are not in your src.xsd yet:
           stockId, quantity, carrierTypeId, dimensions.*, partial, categories, customProperties
           Add them once you know the SAP source fields, then we map them here. -->
    </map>
  </xsl:template>

</xsl:stylesheet>
