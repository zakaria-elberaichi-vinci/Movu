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

  <xsl:template match="/">
    <xsl:variable name="doc" select="if (/ZWMTOID01_EWMS) then /ZWMTOID01_EWMS/IDOC else /IDOC"/>
    <xsl:variable name="hdr" select="$doc/E1LTORH"/>

    <xsl:variable name="xmloutput">
      <map>

        
        <string key="id">{"TO-" || $hdr/TANUM}</string>

        <string key="type">{ if ($hdr/BETYP = 'I') then 'in' else 'out' }</string>

        <null key="due"/>

        
        <string key="terminal">{$hdr/LZNUM}</string>

        
        <string key="priority">{$hdr/TAPRI}</string>

        <string key="orderLineCount">
          {
            let $pal := $hdr/E1LTORI[1]/Z1LTORI/PAL_COUNT
            return (if (exists($pal)) then string($pal) else "")
          }
        </string>

        
        <boolean key="open">true</boolean>

      
        <null key="barcode"/>

        
        <map key="customProperties">
          <string key="sourceapp">SAP</string>
        </map>

       
        <null key="storageProfile"/>

      </map>
    </xsl:variable>

    <xsl:value-of select="xml-to-json($xmloutput, map{'indent': true()})"/>
  </xsl:template>

</xsl:stylesheet>