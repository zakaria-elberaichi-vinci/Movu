<xsl:stylesheet
    xmlns:xs="http://www.w3.org/2001/XMLSchema"
    xmlns:xsl="http://www.w3.org/1999/XSL/Transform"
    xmlns:math="http://www.w3.org/2005/xpath-functions/math"
    xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance"
    xmlns:dm="http://azure.workflow.datamapper"
    xmlns:ef="http://azure.workflow.datamapper.extensions"
    xmlns="http://www.w3.org/2005/xpath-functions"
    exclude-result-prefixes="xsl xs math dm ef"
    version="3.0">

  <xsl:output indent="yes" media-type="text/json" method="text" omit-xml-declaration="yes" />


  <xsl:template match="/">
    <xsl:variable name="json">
      <xsl:apply-templates select="." mode="azure.workflow.datamapper"/>
    </xsl:variable>
    <xsl:value-of select="xml-to-json($json, map{'indent': true()})" />
  </xsl:template>


  <xsl:template match="/" mode="azure.workflow.datamapper">
    <map>

      
      <string key="type">
        <xsl:value-of select="/ZWMTOID01_EWMS/IDOC/E1LTORH/BETYP"/>
      </string>

      
      <string key="terminal">
        <xsl:value-of select="/ZWMTOID01_EWMS/IDOC/E1LTORH/LZNUM"/>
      </string>

      
      <string key="priority">
        <xsl:value-of select="/ZWMTOID01_EWMS/IDOC/E1LTORH/TAPRI"/>
      </string>

      <number key="orderLineCount">
        <xsl:value-of select="count(/ZWMTOID01_EWMS/IDOC/E1LTORH/E1LTORI)"/>
      </number>
     
      <boolean key="open">true</boolean>

      <map key="storageProfile"></map>

    </map>
  </xsl:template>

</xsl:stylesheet>