<?xml version="1.0" encoding="utf-8"?>

<xsl:stylesheet version="1.0"
  xmlns:xsl="http://www.w3.org/1999/XSL/Transform">

  <xsl:output method="xml" indent="yes" encoding="utf-8"/>
  <xsl:strip-space elements="*"/>

  <xsl:template match="/">
    <IDOC>
      <xsl:variable name="notifType" select="/*/notifications/notificationsType"/>
      <xsl:variable name="order" select="/*/notifications/payload/order"/>
      <xsl:variable name="id" select="/*/notifications/payload/id"/>
      <xsl:variable name="hu" select="/*/notifications/payload/handlingUnitId"/>

       <xsl:if test="starts-with($order, 'I-')">
        <E1LTCOX>
               
          <LGNUM>112</LGNUM>

          <LENUM><xsl:value-of select="$hu"/></LENUM>

          
          <VQUIT>X</VQUIT>
          <NLPLA>
            <xsl:choose>
              <xsl:when test="$notifType = 'OrderLineRejected'">MOVUREJECT</xsl:when>
              <xsl:otherwise/>
            </xsl:choose>
          </NLPLA>
        </E1LTCOX>
      </xsl:if>

     
      <xsl:if test="starts-with($order, 'O-')">
        <E1LCOHU>
          <TANUM><xsl:value-of select="$id"/></TANUM>
          <TAPOS>0001</TAPOS>
          <VONHU><xsl:value-of select="$hu"/></VONHU>
          <NACHU><xsl:value-of select="$hu"/></NACHU>
          <HUENT>X</HUENT>
        </E1LCOHU>

        <E1LTCOH>
          <LGNUM>112</LGNUM>
          <TANUM><xsl:value-of select="$id"/></TANUM>
        </E1LTCOH>

        <E1LTCOI>
          <TAPOS>0001</TAPOS>
          <LENUM><xsl:value-of select="$hu"/></LENUM>
          <VQUIT>X</VQUIT>
        </E1LTCOI>
      </xsl:if>

    </IDOC>
  </xsl:template>

</xsl:stylesheet>