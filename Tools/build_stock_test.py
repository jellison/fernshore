"""Use one real guest to move timber over the edge of camp and build there."""
from pathlib import Path
from tempfile import TemporaryDirectory
from lan_test import server, require
from cargo_lan_test import action

with TemporaryDirectory(prefix="fernshore-stock-") as temp:
    root=Path(temp)
    with server(root,"dedicated") as s:
        p=s.join()
        stack=p.camp["StackId"]
        gate=next(x for x in p.camp["Parts"] if x["Kind"]==1)
        def balance(carried,at_camp):
            s.until(lambda: p.camp["TimberLeft"]==at_camp and
                    p.pose()["Bag"].get("timber",0)==carried,"balanced stockpile and satchel")
        def reject(op,**kwargs):
            request=p.make(op,**kwargs)
            p.act(request)
            receipt=s.ack(p,request)
            require(not receipt["Ok"],"Unexpected success "+str(request))
            return receipt["Note"]
        def denied(tool,op,**kwargs):
            before=p.revision
            message=reject(op,**kwargs)
            require(tool in message.lower(),f"Unexpected {op} denial: {message}")
            require(before==p.revision,f"Rejected {op} published an edit")
        site=dict(X=1,Z=5,Kind=0)
        brush=dict(X=-5,Z=9)
        require(p.pose()["Selected"]==-1 and not any(p.pose()["Belt"]),"Expected empty hotbar")
        denied("hammer","place",**site)
        denied("hoe","level",**brush)
        s.gather_pair(p)
        for item,slot in (("hammer",0),("hoe",7)):
            action(s,p,"craft",Id=item)
            action(s,p,"bind",Slot=slot,Item=item)
        denied("hammer","place",**site)
        denied("hoe","level",**brush)
        action(s,p,"select",Slot=7,Item="hoe")
        denied("hammer","place",**site)
        s.changed(p,"level",**brush)
        action(s,p,"select",Slot=0,Item="hammer")
        denied("hoe","level",**brush)
        s.changed(p,"place",**site)
        trial=next(w for w in p.camp["Parts"] if w["Z"]==5)
        action(s,p,"select",Slot=-1)
        denied("hammer","remove",Id=trial["Id"],Kind=0)
        denied("hoe","level",**brush)
        action(s,p,"select",Slot=0,Item="hammer")
        s.changed(p,"remove",Id=trial["Id"],Kind=0)
        balance(0,44)
        print("PASS  Craft, bind and equip both tools. Wrong tool, bare hands and holsters prevent edits",flush=True)
        s.changed(p,"store",Id=stack,Incoming=False,Count=4)
        balance(4,40)
        s.walk(p,"X",-2)
        s.walk(p,"Z",1)
        action(s,p,"select",Slot=-1)
        denied("hammer","refit",Id=gate["Id"],Kind=1)
        s.changed(p,"gate",Id=gate["Id"],Kind=1)
        action(s,p,"select",Slot=0,Item="hammer")
        s.walk(p,"Z",-8)
        reject("store",Id=stack,Incoming=False,Count=4)
        balance(4,40)
        print("PASS  A guest outside camp cannot withdraw supplies remotely",flush=True)
        s.changed(p,"place",X=-1,Z=-15,Kind=0)
        wall=next(w for w in p.camp["Parts"] if w["Z"]==-15)
        balance(0,40)
        require("timber" in reject("place",X=-3,Z=-15,Kind=0).lower(),
                "Remote build failed to check the satchel")
        balance(0,40)
        print("PASS  Distant walls debit the satchel and leave the nearby stockpile untouched",flush=True)
        s.changed(p,"remove",Id=wall["Id"],Kind=0)
        balance(4,40)
        reject("remove",Id=wall["Id"],Kind=0)
        balance(4,40)
        s.walk(p,"Z",7)
        s.changed(p,"store",Id=stack,Incoming=True,Count=4)
        balance(0,44)
        print("PASS  The refund travels back in the satchel exactly once",flush=True)
        s.changed(p,"store",Id=stack,Incoming=False,Count=42)
        balance(42,2)
        s.changed(p,"place",X=1,Z=5,Kind=0)
        balance(40,0)
        part=next(w for w in p.camp["Parts"] if w["Z"]==5)
        s.changed(p,"remove",Id=part["Id"],Kind=0)
        balance(40,4)
        s.changed(p,"store",Id=stack,Incoming=True,Count=40)
        balance(0,44)
        for item,slot in (("hammer",0),("hoe",7)):
            action(s,p,"select",Slot=slot,Item=item)
            action(s,p,"drop",Id=p.player,Item=item,Count=1,Expected="1")
            s.until(lambda:p.pose()["Selected"]==-1 and not p.pose()["Belt"][slot]
                    and not p.pose()["Bag"].get(item), f"{item} unbound")
            action(s,p,"select",False,Slot=slot,Item=item)
        denied("hammer","place",**site)
        denied("hoe","level",**brush)
        print("PASS  Dropped tools cannot be reselected or used from stale slots",flush=True)
        print("PASS  A nearby wall uses camp timber first, tops up from the satchel and refunds to camp",flush=True)
    with server(root,"dedicated") as s:
        restored=s.join(p.profile)
        require(restored.camp==p.camp and restored.pose()["Bag"]==p.pose()["Bag"],"Ledger changed on reload")
        print("PASS  The saved ledger and satchel agree on a second dedicated server",flush=True)
