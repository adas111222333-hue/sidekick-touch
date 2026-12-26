/* Brings an element of a long page into view: in the "center" of it, or at its "start". */
export default (element, place = "center") => element?.scrollIntoView({ block: place });
