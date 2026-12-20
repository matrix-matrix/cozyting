package com.cozyting.app.link

import com.cozyting.app.link.OutputChoice.*
import com.cozyting.app.link.OutputChoice.Transition.*
import org.junit.Assert.*
import org.junit.Test

class OutputChoiceTest {
    @Test fun fourStatesAreDistinct() {
        assertEquals(LOCAL,OutputChoice.current(false,false,false,false))
        assertEquals(PC,OutputChoice.current(false,true,false,false))
        assertEquals(PHONE,OutputChoice.current(true,false,false,false))
        assertEquals(BOTH,OutputChoice.current(true,true,true,true))
    }
    @Test fun waitForHandoffAcknowledgement() {
        assertNull(OutputChoice.current(true,true,true,false))
        assertNull(OutputChoice.current(false,true,true,true))
        assertNull(OutputChoice.current(true,false,true,true))
        assertNull(OutputChoice.current(true,true,false,false))
    }
    @Test fun allSixteenSourceDestinationPairs() {
        val states = listOf(BOTH,PC,PHONE,LOCAL)
        val table = listOf(
            listOf(KEEP,KEEP_PC,HAND_BACK,STOP_BOTH),
            listOf(JOIN,KEEP,RELEASE_TO_PHONE,STOP_PC),
            listOf(JOIN,YIELD_TO_PC,KEEP,STOP_PHONE),
            listOf(JOIN,START_PC,START_PHONE,KEEP),
        )
        for ((i, from) in states.withIndex()) for ((k, to) in states.withIndex()) {
            assertEquals("$from -> $to", table[i][k], from.transitionTo(to))
        }
    }
}
